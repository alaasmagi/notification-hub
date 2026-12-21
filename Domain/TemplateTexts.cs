using System.Globalization;
using System.Text.RegularExpressions;

namespace Domain;

/// <summary>Template text lookup for one language with English fallback and {token} placeholders filled from content.</summary>
public class TemplateTexts
{
    public const string DefaultLanguageCode = "en";

    private static readonly Regex TokenPattern = new(@"\{([A-Za-z][A-Za-z0-9]*)\}", RegexOptions.Compiled);

    private readonly Dictionary<string, string> _values = new();
    private readonly Dictionary<string, object?> _content;

    public TemplateTexts(IEnumerable<TemplateTranslation> translations, string languageCode, TemplateContent content)
    {
        var filled = translations.Where(x => !string.IsNullOrEmpty(x.Value)).ToList();
        foreach (var translation in filled.Where(x => x.LanguageCode == DefaultLanguageCode))
        {
            _values[translation.Key] = translation.Value;
        }
        foreach (var translation in filled.Where(x => x.LanguageCode == languageCode))
        {
            _values[translation.Key] = translation.Value;
        }

        _content = new Dictionary<string, object?>(content.Properties, StringComparer.OrdinalIgnoreCase);
    }

    public string this[string key] => _values.TryGetValue(key, out var value)
        ? TokenPattern.Replace(value, FillToken)
        : throw new KeyNotFoundException($"Template text '{key}' has no value in the requested language or '{DefaultLanguageCode}'.");

    private string FillToken(Match match)
    {
        var name = match.Groups[1].Value;
        return _content.TryGetValue(name, out var value)
            ? Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty
            : throw new KeyNotFoundException($"Template text token '{{{name}}}' has no content value.");
    }
}
