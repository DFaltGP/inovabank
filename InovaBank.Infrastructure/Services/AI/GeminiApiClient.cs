using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Polly.CircuitBreaker;

namespace InovaBank.Infrastructure.Services.AI;

public sealed class GeminiApiClient(
    HttpClient httpClient,
    IOptions<GeminiOptions> options,
    ILogger<GeminiApiClient> logger)
{
    private readonly GeminiOptions _options = options.Value;

    public Task<string?> GenerateTextAsync(string prompt, CancellationToken ct = default)
    {
        var payload = new
        {
            contents = new[]
            {
                new
                {
                    parts = new object[]
                    {
                        new { text = prompt }
                    }
                }
            }
        };

        return SendGenerateContentAsync(payload, ct);
    }

    public Task<string?> GenerateMultimodalAsync(
        string prompt,
        byte[] fileBytes,
        string mimeType,
        CancellationToken ct = default)
    {
        var payload = new
        {
            contents = new[]
            {
                new
                {
                    parts = new object[]
                    {
                        new { text = prompt },
                        new
                        {
                            inline_data = new
                            {
                                mime_type = mimeType,
                                data = Convert.ToBase64String(fileBytes)
                            }
                        }
                    }
                }
            }
        };

        return SendGenerateContentAsync(payload, ct);
    }

    private async Task<string?> SendGenerateContentAsync(object payload, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            logger.LogWarning("Gemini API key is not configured. Skipping generateContent request.");
            return null;
        }

        var endpoint = $"v1beta/models/{_options.Model}:generateContent?key={Uri.EscapeDataString(_options.ApiKey)}";

        try
        {
            using var response = await httpClient.PostAsJsonAsync(endpoint, payload, ct);
            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync(ct);
                logger.LogWarning(
                    "Gemini API returned non-success status code {StatusCode}: {ErrorBody}",
                    (int)response.StatusCode,
                    errorBody);
                return null;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: ct);

            return ExtractText(document.RootElement);
        }
        catch (BrokenCircuitException ex)
        {
            logger.LogWarning(ex, "Gemini API circuit breaker is open.");
            return null;
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(ex, "HTTP error calling Gemini API.");
            return null;
        }
        catch (TaskCanceledException ex)
        {
            logger.LogWarning(ex, "Gemini API request timed out or was canceled.");
            return null;
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "Failed to parse Gemini API JSON response.");
            return null;
        }
    }

    private static string? ExtractText(JsonElement root)
    {
        if (!root.TryGetProperty("candidates", out var candidates) ||
            candidates.ValueKind != JsonValueKind.Array ||
            candidates.GetArrayLength() == 0)
        {
            return null;
        }

        var firstCandidate = candidates[0];
        if (!firstCandidate.TryGetProperty("content", out var content) ||
            !content.TryGetProperty("parts", out var parts) ||
            parts.ValueKind != JsonValueKind.Array ||
            parts.GetArrayLength() == 0)
        {
            return null;
        }

        var firstPart = parts[0];
        if (!firstPart.TryGetProperty("text", out var text) ||
            text.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        return text.GetString();
    }
}
