using Domain;
using DTO.Web;
using DTO.Web.Mappers;
using Xunit;

namespace Tests;

public class TemplateTranslationGridTests
{
    private readonly Template _template = new()
    {
        Id = Guid.NewGuid(),
        Title = """@ViewBag.T["subject"]""",
        Body = """<h1>@ViewBag.T["subject"]</h1><p>@ViewBag.T["greeting"]</p>"""
    };

    [Fact]
    public void Complete_AddsMarkupKeysAsEmptyRowsForEveryLanguage()
    {
        var grid = _template.CompleteTranslations(
        [
            new TemplateTranslation { LanguageCode = "ET ", Key = "subject", Value = "Arve" },
            new TemplateTranslation { LanguageCode = "en", Key = "subject", Value = "Invoice" },
            new TemplateTranslation { LanguageCode = "en", Key = "legacy", Value = "Kept" }
        ]);

        Assert.Equal(
        [
            ("subject", "en", "Invoice"), ("subject", "et", "Arve"),
            ("greeting", "en", ""), ("greeting", "et", ""),
            ("legacy", "en", "Kept"), ("legacy", "et", "")
        ], grid.Select(x => (x.Key, x.LanguageCode, x.Value)));
        Assert.All(grid, x => Assert.Equal(_template.Id, x.TemplateId));
    }

    [Fact]
    public void Complete_WithoutTranslations_HasEnglishColumnOnly()
    {
        var grid = new Template { Title = "Plain", Body = "<p>@Model.Name</p>" }.CompleteTranslations([]);
        Assert.Empty(grid);
        Assert.Equal(["subject", "greeting"], _template.CompleteTranslations([]).Where(x => x.LanguageCode == "en").Select(x => x.Key));
    }

    [Fact]
    public void MissingValues_AreReportedPerLanguage()
    {
        var grid = _template.CompleteTranslations(
        [
            new TemplateTranslation { LanguageCode = "en", Key = "subject", Value = "Invoice" },
            new TemplateTranslation { LanguageCode = "et", Key = "greeting", Value = " " }
        ]);
        Assert.Equal(["greeting"], Template.GetKeysMissingValue(grid, "en"));
        Assert.Equal(["subject", "greeting"], Template.GetKeysMissingValue(grid, "et"));
    }

    [Theory]
    [InlineData("et", true)]
    [InlineData(" FI ", true)]
    [InlineData("pt-br", true)]
    [InlineData("e", false)]
    [InlineData("estonian", false)]
    [InlineData("pt_br", false)]
    [InlineData("", false)]
    public void LanguageCode_Validation(string code, bool valid)
        => Assert.Equal(valid, TemplateTranslation.IsValidLanguageCode(code));

    [Fact]
    public void WebMapper_RoundTripsAndTreatsNullValueAsEmpty()
    {
        var mapper = new TemplateTranslationDtoMapper();
        var original = new TemplateTranslation { LanguageCode = "et", Key = "greeting", Value = "Tere" };
        var roundTrip = mapper.Map(mapper.Map(original))!;
        Assert.Equal((original.LanguageCode, original.Key, original.Value), (roundTrip.LanguageCode, roundTrip.Key, roundTrip.Value));
        Assert.Equal(string.Empty, mapper.Map(new TemplateTranslationDto { LanguageCode = "en", Key = "cta" })!.Value);
    }

    [Fact]
    public void Diff_CreatesUpdatesRemovesAndSkipsUnchangedRows()
    {
        var unchanged = new TemplateTranslation { LanguageCode = "en", Key = "subject", Value = "Invoice" };
        var changed = new TemplateTranslation { LanguageCode = "et", Key = "subject", Value = "Old" };
        var stale = new TemplateTranslation { LanguageCode = "en", Key = "removed", Value = "Gone" };
        var changedId = changed.Id;

        var (created, updated, removed) = TemplateTranslation.Diff([unchanged, changed, stale],
        [
            new TemplateTranslation { LanguageCode = "en", Key = "subject", Value = "Invoice" },
            new TemplateTranslation { LanguageCode = "et", Key = "subject", Value = "Arve" },
            new TemplateTranslation { LanguageCode = "en", Key = "greeting", Value = "Hi" }
        ]);

        Assert.Equal(["greeting"], created.Select(x => x.Key));
        var update = Assert.Single(updated);
        Assert.Equal((changedId, "Arve"), (update.Id, update.Value));
        Assert.Same(stale, Assert.Single(removed));
    }
}
