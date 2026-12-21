using System.Net;
using Contracts.External.Models;
using Domain;
using External.RazorLight;
using Xunit;

namespace Tests;

public class LocalizedTemplateSnapshotTests
{
    private const string Layout = """
        <!doctype html>
        <html lang="@ViewBag.Locale">
        <body>
          <h1>@ViewBag.T["heading"]</h1>
          <p>@ViewBag.T["greeting"]</p>
          <p>@ViewBag.T["intro"]</p>
          <p><a href="@Model.ActionLink">@ViewBag.T["cta"]</a></p>
          <p>@ViewBag.T["footer"]</p>
        </body>
        </html>
        """;

    private const string Legacy = """
        <!doctype html>
        <html lang="@ViewBag.Locale">
        <body>
          <h1>{heading}</h1>
          <p>{greeting}</p>
          <p>{intro}</p>
          <p><a href="@Model.ActionLink">{cta}</a></p>
          <p>{footer}</p>
        </body>
        </html>
        """;

    private static readonly Dictionary<string, Dictionary<string, (string Legacy, string Translation)>> Texts = new()
    {
        ["email-user-verify"] = new()
        {
            ["en"] = ("Confirm your email address", "Confirm your email address"),
            ["et"] = ("Kinnita oma e-posti aadress", "Kinnita oma e-posti aadress")
        },
        ["email-user-password-reset"] = new()
        {
            ["en"] = ("Reset your password", "Reset your password"),
            ["et"] = ("Lähtesta oma parool", "Lähtesta oma parool")
        },
        ["email-user-2fa-otp"] = new()
        {
            ["en"] = ("Your verification code", "Your verification code"),
            ["et"] = ("Sinu kinnituskood", "Sinu kinnituskood")
        },
        ["monthly-invoice"] = new()
        {
            ["en"] = ("Your invoice for 2026-10", "Your invoice for {month}"),
            ["et"] = ("Sinu arve: 2026-10", "Sinu arve: {month}")
        }
    };

    private static readonly Dictionary<string, Dictionary<string, (string Legacy, string Translation)>> Body = new()
    {
        ["en"] = new()
        {
            ["greeting"] = ("Hi @Model.FullName,", "Hi {fullName},"),
            ["intro"] = ("The link expires in @Model.ValidForMinutes minutes. Code: @Model.Code", "The link expires in {validForMinutes} minutes. Code: {code}"),
            ["cta"] = ("Continue", "Continue"),
            ["footer"] = ("You received this because of your account & settings.", "You received this because of your account & settings.")
        },
        ["et"] = new()
        {
            ["greeting"] = ("Tere, @Model.FullName!", "Tere, {fullName}!"),
            ["intro"] = ("Link aegub @Model.ValidForMinutes minuti pärast. Kood: @Model.Code", "Link aegub {validForMinutes} minuti pärast. Kood: {code}"),
            ["cta"] = ("Jätka", "Jätka"),
            ["footer"] = ("Said selle kirja oma konto ja seadete tõttu.", "Said selle kirja oma konto ja seadete tõttu.")
        }
    };

    public static TheoryData<string, string> Cases()
    {
        var data = new TheoryData<string, string>();
        foreach (var type in Texts.Keys)
        {
            data.Add(type, "en");
            data.Add(type, "et");
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task OneTemplateWithTranslations_MatchesLegacyPerLanguageTemplate(string type, string language)
    {
        var renderer = new RazorEmailTemplateRenderer();
        var heading = Texts[type][language];
        var legacyBody = Body[language].Aggregate(Legacy.Replace("{heading}", heading.Legacy),
            (body, text) => body.Replace("{" + text.Key + "}", text.Value.Legacy));
        var legacy = new Template { Id = Guid.NewGuid(), Title = heading.Legacy, Body = legacyBody };
        var localized = new Template { Id = Guid.NewGuid(), Title = """@ViewBag.T["heading"]""", Body = Layout };
        var translations = Texts[type]
            .Select(x => new TemplateTranslation { LanguageCode = x.Key, Key = "heading", Value = x.Value.Translation })
            .Concat(Body.SelectMany(language => language.Value.Select(text => new TemplateTranslation
            {
                LanguageCode = language.Key, Key = text.Key, Value = text.Value.Translation
            })))
            .ToList();

        var expected = await renderer.RenderAsync(legacy, Model(language, []));
        var actual = await renderer.RenderAsync(localized, Model(language, translations));

        Assert.Equal(WebUtility.HtmlDecode(expected.Subject), WebUtility.HtmlDecode(actual.Subject));
        Assert.Equal(WebUtility.HtmlDecode(expected.HtmlBody), WebUtility.HtmlDecode(actual.HtmlBody));
    }

    [Fact]
    public async Task MissingEnglishKey_FailsTheRender()
    {
        var template = new Template { Id = Guid.NewGuid(), Title = "Subject", Body = """<p>@ViewBag.T["greeting"]</p>""" };
        await Assert.ThrowsAnyAsync<Exception>(() => new RazorEmailTemplateRenderer().RenderAsync(template,
            Model("et", [new TemplateTranslation { LanguageCode = "fi", Key = "greeting", Value = "Hei" }])));
    }

    [Fact]
    public async Task TranslationValues_AreHtmlEncoded()
    {
        var template = new Template { Id = Guid.NewGuid(), Title = "Subject", Body = """<p>@ViewBag.T["greeting"]</p>""" };
        var rendered = await new RazorEmailTemplateRenderer().RenderAsync(template,
            Model("en", [new TemplateTranslation { LanguageCode = "en", Key = "greeting", Value = "<b>{fullName}</b>" }]));
        Assert.Equal("<p>&lt;b&gt;Mari Kask&lt;/b&gt;</p>", rendered.HtmlBody);
    }

    private static EmailTemplateModel Model(string language, IReadOnlyList<TemplateTranslation> translations)
    {
        var content = new TemplateContent
        {
            Properties = new Dictionary<string, object?>
            {
                ["FullName"] = "Mari Kask", ["ValidForMinutes"] = 5L, ["Code"] = "123456",
                ["ActionLink"] = "https://identity.example.com/verify?key=dummy&client_id=test", ["Month"] = "2026-10"
            }
        };
        return new EmailTemplateModel
        {
            Content = content,
            Branding = new EmailBranding(),
            Fmt = new LocaleFormatter(language),
            Locale = language,
            Texts = new TemplateTexts(translations, language, content)
        };
    }
}
