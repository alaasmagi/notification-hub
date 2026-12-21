using System.Text.RegularExpressions;
using Base.Domain;

namespace Domain;

public class TemplateTranslation : BaseEntity
{
    private static readonly Regex LanguageCodePattern = new("^[a-z]{2,3}(-[a-z0-9]{2,8})?$", RegexOptions.Compiled);

    public Guid TemplateId { get; set; }
    public string LanguageCode { get; set; } = default!;
    public string Key { get; set; } = default!;
    public string Value { get; set; } = string.Empty;

    public static string NormalizeLanguageCode(string? languageCode)
    {
        return (languageCode ?? string.Empty).Trim().ToLowerInvariant();
    }

    public static bool IsValidLanguageCode(string? languageCode)
    {
        return LanguageCodePattern.IsMatch(NormalizeLanguageCode(languageCode));
    }

    // Matches rows by language and key; changed rows keep the stored Id so only their value is updated.
    public static (IReadOnlyList<TemplateTranslation> Created, IReadOnlyList<TemplateTranslation> Updated, IReadOnlyList<TemplateTranslation> Removed)
        Diff(IEnumerable<TemplateTranslation> stored, IEnumerable<TemplateTranslation> wanted)
    {
        var remaining = stored.ToDictionary(x => (x.LanguageCode, x.Key));
        var created = new List<TemplateTranslation>();
        var updated = new List<TemplateTranslation>();
        foreach (var translation in wanted)
        {
            if (!remaining.Remove((translation.LanguageCode, translation.Key), out var current))
            {
                created.Add(translation);
            }
            else if (current.Value != translation.Value)
            {
                current.Value = translation.Value;
                updated.Add(current);
            }
        }

        return (created, updated, remaining.Values.ToList());
    }
}
