using System.Net;
using System.Text;
using FluentAssertions;
using InovaBank.Domain.Primitives;
using InovaBank.Infrastructure.Services.AI;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace InovaBank.UnitTests.AI;

public class GeminiDocumentValidationServiceTests
{
    private static GeminiDocumentValidationService CreateService(
        StubHttpMessageHandler handler,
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
        return new GeminiDocumentValidationService(client);
    }

    [Theory]
    [InlineData("Approved", KycVerdict.Approved)]
    [InlineData("Rejected", KycVerdict.Rejected)]
    [InlineData("NeedsReview", KycVerdict.NeedsReview)]
    public void ParseResponse_WithValidJson_ShouldReturnExpectedVerdict(string verdictText, KycVerdict expectedVerdict)
    {
        // Arrange
        var rawJson = $$"""
            {
              "verdict": "{{verdictText}}",
              "documentType": "Contrato Social",
              "reasons": ["Documento legível"],
              "summary": "Análise concluída."
            }
            """;

        // Act
        var result = GeminiDocumentValidationService.ParseResponse(rawJson);

        // Assert
        result.Verdict.Should().Be(expectedVerdict);
        result.DocumentType.Should().Be("Contrato Social");
        result.Reasons.Should().ContainSingle().Which.Should().Be("Documento legível");
        result.Summary.Should().Be("Análise concluída.");
    }

    [Fact]
    public void ParseResponse_WithMarkdownCodeFences_ShouldStripFencesAndParseJson()
    {
        // Arrange
        const string rawResponse = """
            ```json
            {
              "verdict": "Approved",
              "documentType": "Cartão CNPJ",
              "reasons": ["CNPJ confere"],
              "summary": "Válido"
            }
            ```
            """;

        // Act
        var result = GeminiDocumentValidationService.ParseResponse(rawResponse);

        // Assert
        result.Verdict.Should().Be(KycVerdict.Approved);
        result.DocumentType.Should().Be("Cartão CNPJ");
        result.Reasons.Should().ContainSingle().Which.Should().Be("CNPJ confere");
        result.Summary.Should().Be("Válido");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{ not valid json")]
    [InlineData("""{ "verdict": "UnknownVerdict", "documentType": "Outro" }""")]
    public void ParseResponse_OnNullEmptyInvalidOrUnknownVerdict_ShouldFallbackToNeedsReview(string? rawResponse)
    {
        // Act
        var result = GeminiDocumentValidationService.ParseResponse(rawResponse);

        // Assert
        result.Verdict.Should().Be(KycVerdict.NeedsReview);
        result.DocumentType.Should().BeNull();
        result.Reasons.Should().ContainSingle()
            .Which.Should().Be("Não foi possível validar o documento automaticamente.");
        result.Summary.Should().Be("Validação encaminhada para análise manual.");
    }

    [Fact]
    public async Task ValidateAsync_WhenGeminiReturnsValidResponse_ShouldReturnParsedResult()
    {
        // Arrange
        const string innerJson = """{\"verdict\":\"Approved\",\"documentType\":\"Cartão CNPJ\",\"reasons\":[\"Legível\"],\"summary\":\"OK\"}""";
        var geminiPayload = $$"""
            {
              "candidates": [
                {
                  "content": {
                    "parts": [
                      { "text": "{{innerJson}}" }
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
        var service = CreateService(handler);

        // Act
        var result = await service.ValidateAsync(
            [1, 2, 3],
            "application/pdf",
            "11222333000181",
            "InovaBank LTDA");

        // Assert
        result.Verdict.Should().Be(KycVerdict.Approved);
        result.DocumentType.Should().Be("Cartão CNPJ");
        result.Reasons.Should().ContainSingle().Which.Should().Be("Legível");
        result.Summary.Should().Be("OK");
        handler.CallCount.Should().Be(1);
    }

    [Fact]
    public async Task ValidateAsync_WhenHttpReturns500_ShouldReturnFallbackNeedsReview()
    {
        // Arrange
        var handler = new StubHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.InternalServerError));
        var service = CreateService(handler);

        // Act
        var result = await service.ValidateAsync(
            [1, 2, 3],
            "application/pdf",
            "11222333000181",
            "InovaBank LTDA");

        // Assert
        result.Verdict.Should().Be(KycVerdict.NeedsReview);
        result.Reasons.Should().ContainSingle()
            .Which.Should().Be("Não foi possível validar o documento automaticamente.");
        handler.CallCount.Should().Be(1);
    }

    [Fact]
    public async Task ValidateAsync_WhenApiKeyIsEmpty_ShouldReturnFallbackWithoutCallingHttp()
    {
        // Arrange
        var handler = new StubHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK));
        var service = CreateService(handler, apiKey: string.Empty);

        // Act
        var result = await service.ValidateAsync(
            [1, 2, 3],
            "application/pdf",
            "11222333000181",
            "InovaBank LTDA");

        // Assert
        result.Verdict.Should().Be(KycVerdict.NeedsReview);
        handler.CallCount.Should().Be(0);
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
