using System.Net;
using System.Text;
using FluentAssertions;
using InovaBank.Infrastructure.Services.AI;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace InovaBank.UnitTests.AI;

public class GeminiApiClientTests
{
    private static GeminiApiClient CreateClient(
        StubHttpMessageHandler handler,
        string apiKey = "test-api-key",
        string model = "gemini-2.5-flash")
    {
        var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://generativelanguage.googleapis.com/")
        };

        var options = Options.Create(new GeminiOptions
        {
            ApiKey = apiKey,
            Model = model,
            BaseUrl = "https://generativelanguage.googleapis.com/",
            TimeoutSeconds = 15
        });

        return new GeminiApiClient(httpClient, options, NullLogger<GeminiApiClient>.Instance);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GenerateTextAsync_WhenApiKeyIsBlank_ShouldReturnNullWithoutCallingHttp(string apiKey)
    {
        // Arrange
        var handler = new StubHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK));
        var client = CreateClient(handler, apiKey: apiKey);

        // Act
        var result = await client.GenerateTextAsync("hello");

        // Assert
        result.Should().BeNull();
        handler.CallCount.Should().Be(0);
    }

    [Fact]
    public async Task GenerateTextAsync_WhenResponseIsValidGeminiJson_ShouldExtractCandidateText()
    {
        // Arrange
        const string geminiPayload = """
            {
              "candidates": [
                {
                  "content": {
                    "parts": [
                      { "text": "Alimentação" }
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
        var client = CreateClient(handler);

        // Act
        var result = await client.GenerateTextAsync("Classifique: Padaria");

        // Assert
        result.Should().Be("Alimentação");
        handler.CallCount.Should().Be(1);
    }

    [Fact]
    public async Task GenerateTextAsync_WhenHttpReturns500_ShouldReturnNull()
    {
        // Arrange
        var handler = new StubHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.InternalServerError));
        var client = CreateClient(handler);

        // Act
        var result = await client.GenerateTextAsync("hello");

        // Assert
        result.Should().BeNull();
        handler.CallCount.Should().Be(1);
    }

    [Fact]
    public async Task GenerateTextAsync_WhenResponseJsonIsMalformed_ShouldReturnNull()
    {
        // Arrange
        var handler = new StubHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{ invalid json", Encoding.UTF8, "application/json")
            });
        var client = CreateClient(handler);

        // Act
        var result = await client.GenerateTextAsync("hello");

        // Assert
        result.Should().BeNull();
        handler.CallCount.Should().Be(1);
    }

    [Fact]
    public async Task GenerateTextAsync_WhenTaskCanceledExceptionIsThrown_ShouldReturnNull()
    {
        // Arrange
        var handler = new StubHttpMessageHandler(_ => throw new TaskCanceledException("timeout"));
        var client = CreateClient(handler);

        // Act
        var result = await client.GenerateTextAsync("hello");

        // Assert
        result.Should().BeNull();
        handler.CallCount.Should().Be(1);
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
}
