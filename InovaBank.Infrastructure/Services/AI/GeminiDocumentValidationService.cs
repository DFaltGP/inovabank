using System.Text.Json;
using InovaBank.Domain.Interfaces;
using InovaBank.Domain.Primitives;

namespace InovaBank.Infrastructure.Services.AI;

public sealed class GeminiDocumentValidationService(GeminiApiClient geminiApiClient) : IDocumentValidationService
{
    private static readonly DocumentValidationResult FallbackResult = new(
        KycVerdict.NeedsReview,
        null,
        ["Não foi possível validar o documento automaticamente."],
        "Validação encaminhada para análise manual.");

    public async Task<DocumentValidationResult> ValidateAsync(
        byte[] documentBytes,
        string contentType,
        string expectedCnpj,
        string expectedRazaoSocial,
        CancellationToken ct = default)
    {
        var prompt = BuildPrompt(expectedCnpj, expectedRazaoSocial);

        var rawResponse = await geminiApiClient.GenerateMultimodalAsync(
            prompt,
            documentBytes,
            contentType,
            ct);

        return ParseResponse(rawResponse);
    }

    public static DocumentValidationResult ParseResponse(string? rawResponse)
    {
        if (string.IsNullOrWhiteSpace(rawResponse))
            return FallbackResult;

        var cleaned = StripMarkdownFences(rawResponse);
        if (string.IsNullOrWhiteSpace(cleaned))
            return FallbackResult;

        try
        {
            using var document = JsonDocument.Parse(cleaned);
            var root = document.RootElement;

            if (root.ValueKind != JsonValueKind.Object)
                return FallbackResult;

            if (!TryGetPropertyIgnoreCase(root, "verdict", out var verdictElement) ||
                verdictElement.ValueKind != JsonValueKind.String)
            {
                return FallbackResult;
            }

            var verdictText = verdictElement.GetString();
            if (string.IsNullOrWhiteSpace(verdictText) ||
                !Enum.TryParse<KycVerdict>(verdictText.Trim(), ignoreCase: true, out var verdict))
            {
                return FallbackResult;
            }

            string? documentType = null;
            if (TryGetPropertyIgnoreCase(root, "documentType", out var docTypeElement) &&
                docTypeElement.ValueKind == JsonValueKind.String)
            {
                documentType = docTypeElement.GetString();
            }

            var reasons = new List<string>();
            if (TryGetPropertyIgnoreCase(root, "reasons", out var reasonsElement) &&
                reasonsElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in reasonsElement.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.String)
                    {
                        var reason = item.GetString();
                        if (!string.IsNullOrWhiteSpace(reason))
                            reasons.Add(reason);
                    }
                }
            }

            string? summary = null;
            if (TryGetPropertyIgnoreCase(root, "summary", out var summaryElement) &&
                summaryElement.ValueKind == JsonValueKind.String)
            {
                summary = summaryElement.GetString();
            }

            return new DocumentValidationResult(verdict, documentType, reasons, summary);
        }
        catch (JsonException)
        {
            return FallbackResult;
        }
    }

    private static string BuildPrompt(string expectedCnpj, string expectedRazaoSocial)
    {
        return $$"""
            Você é um analista de KYC bancário. Analise o documento enviado (imagem ou PDF) e valide-o contra os dados cadastrais esperados abaixo:
            - CNPJ esperado: {{expectedCnpj}}
            - Razão Social esperada: {{expectedRazaoSocial}}

            Avalie:
            1. Legibilidade do documento.
            2. Tipo de documento societário/fiscal (ex.: Contrato Social, Cartão CNPJ, Estatuto Social, etc.).
            3. Consistência do CNPJ e da Razão Social encontrados no documento com os valores esperados.

            Responda ESTRITAMENTE em JSON válido, sem texto adicional e sem comentários, seguindo exatamente o formato:
            { "verdict": "Approved" | "NeedsReview" | "Rejected", "documentType": "...", "reasons": ["..."], "summary": "..." }

            Use:
            - "Approved" quando o documento for legível, válido para KYC e os dados conferirem.
            - "NeedsReview" quando houver dúvida, baixa legibilidade parcial ou necessidade de análise manual.
            - "Rejected" quando o documento for inválido, ilegível ou divergir claramente dos dados esperados.
            """;
    }

    private static string StripMarkdownFences(string input)
    {
        var trimmed = input.Trim();

        if (!trimmed.StartsWith("```", StringComparison.Ordinal))
            return trimmed;

        var firstNewLine = trimmed.IndexOf('\n');
        if (firstNewLine < 0)
            return string.Empty;

        var content = trimmed[(firstNewLine + 1)..];
        var lastFence = content.LastIndexOf("```", StringComparison.Ordinal);
        if (lastFence >= 0)
            content = content[..lastFence];

        return content.Trim();
    }

    private static bool TryGetPropertyIgnoreCase(JsonElement obj, string propertyName, out JsonElement value)
    {
        foreach (var property in obj.EnumerateObject())
        {
            if (string.Equals(property.Name, propertyName, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }

        value = default;
        return false;
    }
}
