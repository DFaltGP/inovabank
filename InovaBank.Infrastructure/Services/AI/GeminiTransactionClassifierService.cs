using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using InovaBank.Domain.Interfaces;

namespace InovaBank.Infrastructure.Services.AI;

public sealed partial class GeminiTransactionClassifierService(
    GeminiApiClient geminiClient,
    ICacheService cacheService) : ITransactionClassifierService
{
    public const string DefaultCategory = "Outros";
    private const string CacheKeyPrefix = "tx-category:";
    private const int MaxRawCacheKeyDescriptionLength = 128;
    private static readonly TimeSpan CacheDuration = TimeSpan.FromDays(7);

    public static readonly IReadOnlyList<string> AllowedCategories =
    [
        "Alimentação",
        "Transporte",
        "Fornecedores",
        "Serviços",
        "Impostos",
        "Salários",
        "Transferências",
        "Outros"
    ];

    private static readonly Dictionary<string, string> CategoryLookup = BuildCategoryLookup();

    public async Task<string> ClassifyAsync(string description, CancellationToken ct = default)
    {
        var normalized = NormalizeDescription(description);
        if (string.IsNullOrEmpty(normalized))
            return DefaultCategory;

        var cacheKey = BuildCacheKey(normalized);
        var cached = await cacheService.GetAsync<string>(cacheKey, ct);
        if (!string.IsNullOrWhiteSpace(cached))
            return cached;

        var prompt = BuildPrompt(normalized);
        var rawResponse = await geminiClient.GenerateTextAsync(prompt, ct);
        var category = ParseCategory(rawResponse);

        if (category is null)
            return DefaultCategory;

        await cacheService.SetAsync(cacheKey, category, CacheDuration, ct);
        return category;
    }

    public static string NormalizeDescription(string description)
    {
        if (string.IsNullOrWhiteSpace(description))
            return string.Empty;

        return WhitespaceRegex().Replace(description.Trim().ToLowerInvariant(), " ");
    }

    public static string? ParseCategory(string? rawResponse)
    {
        if (string.IsNullOrWhiteSpace(rawResponse))
            return null;

        var cleaned = StripPunctuationAndWhitespace(rawResponse);
        if (string.IsNullOrEmpty(cleaned))
            return null;

        if (CategoryLookup.TryGetValue(cleaned, out var exact))
            return exact;

        var folded = RemoveDiacritics(cleaned);
        return CategoryLookup.TryGetValue(folded, out var matched) ? matched : null;
    }

    private static string BuildCacheKey(string normalizedDescription)
    {
        if (normalizedDescription.Length <= MaxRawCacheKeyDescriptionLength)
            return $"{CacheKeyPrefix}{normalizedDescription}";

        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(normalizedDescription));
        return $"{CacheKeyPrefix}sha256:{Convert.ToHexStringLower(hashBytes)}";
    }

    private static string BuildPrompt(string normalizedDescription) =>
        $"Classifique a descrição de transação bancária em EXATAMENTE uma das categorias abaixo: " +
        $"{string.Join(", ", AllowedCategories)}. " +
        $"Responda APENAS com o nome exato da categoria, sem pontuação ou texto adicional. " +
        $"Descrição: \"{normalizedDescription}\"";

    private static Dictionary<string, string> BuildCategoryLookup()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var category in AllowedCategories)
        {
            var normalized = StripPunctuationAndWhitespace(category);
            map[normalized] = category;
            map[RemoveDiacritics(normalized)] = category;
        }

        return map;
    }

    private static string StripPunctuationAndWhitespace(string value)
    {
        var sb = new StringBuilder(value.Length);
        foreach (var ch in value)
        {
            if (char.IsLetterOrDigit(ch))
                sb.Append(char.ToLowerInvariant(ch));
        }

        return sb.ToString();
    }

    private static string RemoveDiacritics(string value)
    {
        var normalized = value.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);

        foreach (var ch in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                sb.Append(ch);
        }

        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();
}
