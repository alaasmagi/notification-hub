namespace DTO.Web;

public class TemplateTranslationDto
{
    public string LanguageCode { get; set; } = default!;
    public string Key { get; set; } = default!;
    public string? Value { get; set; }
}
