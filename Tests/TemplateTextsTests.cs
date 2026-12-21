using Domain;
using Xunit;

namespace Tests;

public class TemplateTextsTests
{
    private static readonly TemplateTranslation[] Translations =
    [
        new() { LanguageCode = "en", Key = "greeting", Value = "Hi {fullName}," },
        new() { LanguageCode = "et", Key = "greeting", Value = "Tere, {fullName}!" },
        new() { LanguageCode = "en", Key = "footer", Value = "Thanks" },
        new() { LanguageCode = "et", Key = "footer", Value = "" },
        new() { LanguageCode = "et", Key = "only-et", Value = "Ainult eesti" }
    ];

    private static readonly TemplateContent Content = new()
    {
        Properties = new Dictionary<string, object?> { ["FullName"] = "Mari Kask", ["Amount"] = 97.87m, ["Count"] = 2L }
    };

    [Theory]
    [InlineData("et", "greeting", "Tere, Mari Kask!")]
    [InlineData("en", "greeting", "Hi Mari Kask,")]
    [InlineData("et", "footer", "Thanks")]
    [InlineData("fi", "greeting", "Hi Mari Kask,")]
    [InlineData("et", "only-et", "Ainult eesti")]
    public void Lookup_UsesRequestedLanguageThenEnglish(string language, string key, string expected)
        => Assert.Equal(expected, new TemplateTexts(Translations, language, Content)[key]);

    [Theory]
    [InlineData("en", "only-et")]
    [InlineData("et", "unknown")]
    public void MissingKey_Throws(string language, string key)
        => Assert.Throws<KeyNotFoundException>(() => new TemplateTexts(Translations, language, Content)[key]);

    [Fact]
    public void Tokens_UseInvariantContentValues()
    {
        var texts = new TemplateTexts(
            [new TemplateTranslation { LanguageCode = "en", Key = "total", Value = "{count} items, {amount} EUR" }], "en", Content);
        Assert.Equal("2 items, 97.87 EUR", texts["total"]);
    }

    [Fact]
    public void UnknownToken_Throws()
    {
        var texts = new TemplateTexts(
            [new TemplateTranslation { LanguageCode = "en", Key = "cta", Value = "Pay {missing}" }], "en", Content);
        Assert.Throws<KeyNotFoundException>(() => texts["cta"]);
    }

    [Fact]
    public void Template_ListsTextKeysFromSubjectAndBody()
    {
        var template = new Template
        {
            Title = """@ViewBag.T["subject"]""",
            Body = """<h1>@ViewBag.T["subject"]</h1><p>@ViewBag.T["greeting"]</p><p>@Model.Name</p>"""
        };
        Assert.Equal(["subject", "greeting"], template.GetTextKeys());
    }
}
