using System.Net;
using System.Text;
using FluentAssertions;
using InovaBank.Domain.Interfaces;
using InovaBank.Infrastructure.Services.AI;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace InovaBank.UnitTests.AI;

public class GeminiTransactionClassifierServiceTests
{
    private static GeminiTransactionClassifierService CreateService(
        StubHttpMessageHandler handler,
        FakeCacheService cache,
        string apiKey = "test-api-key")
    {
        var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://generativelanguage.googleapis.com/")
        };

        var options = Options.Create(new GeminiOptions
        {
            ApiKey = apiKey,
            Model = "gemini-2.5-flash",
            BaseUrl = "https://generativelanguage.googleapis.com/",
            TimeoutSeconds = 15
        });

        var client = new GeminiApiClient(httpClient, options, NullLogger<GeminiApiClient>.Instance);
        return new GeminiTransactionClassifierService(client, cache);
    }

    [Theory]
    [InlineData("  PADARIA   Central\tSP  ", "padaria central sp")]
    [InlineData("Uber   Trip", "uber trip")]
    [InlineData("", "")]
    [InlineData("   ", "")]
    public void NormalizeDescription_ShouldTrimLowercaseAndCollapseWhitespace(string input, string expected)
    {
        // Act
        var result = GeminiTransactionClassifierService.NormalizeDescription(input);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("Alimentação", "Alimentação")]
    [InlineData("alimentacao", "Alimentação")]
    [InlineData("SERVIÇOS.", "Serviços")]
    [InlineData("  transferencias! ", "Transferências")]
    [InlineData("Outros", "Outros")]
    [InlineData("CategoriaInexistente", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void ParseCategory_ShouldMatchCanonicalCategoryOrReturnNull(string? rawResponse, string? expected)
    {
        // Act
        var result = GeminiTransactionClassifierService.ParseCategory(rawResponse);

        // Assert
        result.Should().Be(expected);
    }

    [Fact]
    public async Task ClassifyAsync_OnCacheHit_ShouldReturnCachedValueWithoutCallingHttp()
    {
        // Arrange
        var handler = new StubHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK));
        var cache = new FakeCacheService();
        await cache.SetAsync("tx-category:padaria central", "Alimentação", TimeSpan.FromDays(7));
        cache.ResetCounts();

        var service = CreateService(handler, cache);

        // Act
        var result = await service.ClassifyAsync("  Padaria   Central ");

        // Assert
        result.Should().Be("Alimentação");
        handler.CallCount.Should().Be(0);
        cache.GetCount.Should().Be(1);
        cache.SetCount.Should().Be(0);
    }

    [Fact]
    public async Task ClassifyAsync_OnCacheMissWithValidGeminiResponse_ShouldCacheFor7DaysAndReturnCanonicalCategory()
    {
        // Arrange
        const string geminiPayload = """
            {
              "candidates": [
                {
                  "content": {
                    "parts": [
                      { "text": "alimentacao." }
                    ]
                  }
                }
              ]
            }
            """;

        var handler = new StubHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(geminiPayload, Encoding.UTF8, "application/json")
            });
        var cache = new FakeCacheService();
        var service = CreateService(handler, cache);

        // Act
        var result = await service.ClassifyAsync("Restaurante Sabor");

        // Assert
        result.Should().Be("Alimentação");
        handler.CallCount.Should().Be(1);
        cache.SetCount.Should().Be(1);
        cache.LastSetKey.Should().Be("tx-category:restaurante sabor");
        cache.LastSetExpiration.Should().Be(TimeSpan.FromDays(7));
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "")]
    [InlineData(HttpStatusCode.OK, """{"candidates":[{"content":{"parts":[{"text":""}]}}]}""")]
    [InlineData(HttpStatusCode.OK, """{"candidates":[{"content":{"parts":[{"text":"Desconhecida"}]}}]}""")]
    public async Task ClassifyAsync_WhenHttpFailsOrUnmatched_ShouldReturnOutrosWithoutCaching(
        HttpStatusCode statusCode,
        string responseBody)
    {
        // Arrange
        var handler = new StubHttpMessageHandler(_ =>
            new HttpResponseMessage(statusCode)
            {
                Content = new StringContent(responseBody, Encoding.UTF8, "application/json")
            });
        var cache = new FakeCacheService();
        var service = CreateService(handler, cache);

        // Act
        var result = await service.ClassifyAsync("Compra misteriosa");

        // Assert
        result.Should().Be("Outros");
        handler.CallCount.Should().Be(1);
        cache.SetCount.Should().Be(0);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ClassifyAsync_WhenDescriptionIsBlank_ShouldReturnOutrosWithoutCallingHttpOrCache(string description)
    {
        // Arrange
        var handler = new StubHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK));
        var cache = new FakeCacheService();
        var service = CreateService(handler, cache);

        // Act
        var result = await service.ClassifyAsync(description);

        // Assert
        result.Should().Be("Outros");
        handler.CallCount.Should().Be(0);
        cache.GetCount.Should().Be(0);
        cache.SetCount.Should().Be(0);
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
        : HttpMessageHandler
    {
        public int CallCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            CallCount++;
            return Task.FromResult(responder(request));
        }
    }

    private sealed class FakeCacheService : ICacheService
    {
        private readonly Dictionary<string, object?> _store = new();

        public int GetCount { get; private set; }
        public int SetCount { get; private set; }
        public string? LastSetKey { get; private set; }
        public TimeSpan? LastSetExpiration { get; private set; }

        public void ResetCounts()
        {
            GetCount = 0;
            SetCount = 0;
        }

        public Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
        {
            GetCount++;
            if (_store.TryGetValue(key, out var value) && value is T typed)
                return Task.FromResult<T?>(typed);

            return Task.FromResult<T?>(default);
        }

        public Task SetAsync<T>(
            string key,
            T value,
            TimeSpan? expiration = null,
            CancellationToken cancellationToken = default)
        {
            SetCount++;
            LastSetKey = key;
            LastSetExpiration = expiration;
            _store[key] = value;
            return Task.CompletedTask;
        }

        public Task RemoveAsync(string key, CancellationToken cancellationToken = default)
        {
            _store.Remove(key);
            return Task.CompletedTask;
        }

        public Task<bool> SetIfNotExistsAsync<T>(
            string key,
            T value,
            TimeSpan? expiration = null,
            CancellationToken cancellationToken = default)
        {
            if (_store.ContainsKey(key))
                return Task.FromResult(false);

            SetCount++;
            LastSetKey = key;
            LastSetExpiration = expiration;
            _store[key] = value;
            return Task.FromResult(true);
        }
    }
}
