using System.Text.RegularExpressions;
using Base.Domain;

namespace Domain;

public class Template : BaseEntity
{
    private static readonly Regex TextKeyPattern = new(@"\bT\[""([^""]+)""\]", RegexOptions.Compiled);

    public Guid NotificationTypeId { get; set; }
    public EChannel Channel { get; set; }
    public string Tenant { get; set; } = string.Empty;
    public string Title { get; set; } = default!;
    public string Body { get; set; } = default!;
    public bool IsActive { get; set; } = true;

    public IReadOnlyList<string> GetTextKeys()
    {
        return TextKeyPattern.Matches(Title + "\n" + Body)
            .Select(match => match.Groups[1].Value)
            .Distinct()
            .ToList();
    }

    public IReadOnlyList<TemplateTranslation> CompleteTranslations(IEnumerable<TemplateTranslation> translations)
    {
        var given = new Dictionary<(string LanguageCode, string Key), string>();
        foreach (var translation in translations.Where(x => !string.IsNullOrWhiteSpace(x.Key)))
        {
            given[(TemplateTranslation.NormalizeLanguageCode(translation.LanguageCode), translation.Key.Trim())] = translation.Value ?? string.Empty;
        }

        var languages = given.Keys.Select(x => x.LanguageCode)
            .Where(x => x != TemplateTexts.DefaultLanguageCode)
            .Distinct().Order()
            .Prepend(TemplateTexts.DefaultLanguageCode)
            .ToList();
        var keys = GetTextKeys().Concat(given.Keys.Select(x => x.Key)).Distinct().ToList();

        return keys.SelectMany(key => languages.Select(language => new TemplateTranslation
        {
            TemplateId = Id,
            LanguageCode = language,
            Key = key,
            Value = given.GetValueOrDefault((language, key), string.Empty)
        })).ToList();
    }

    public static IReadOnlyList<string> GetKeysMissingValue(IEnumerable<TemplateTranslation> translations, string languageCode)
    {
        return translations
            .Where(x => x.LanguageCode == languageCode && string.IsNullOrWhiteSpace(x.Value))
            .Select(x => x.Key)
            .ToList();
    }
}
