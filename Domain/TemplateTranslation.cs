using Base.Domain;

namespace Domain;

public class TemplateTranslation : BaseEntity
{
    public Guid TemplateId { get; set; }
    public string LanguageCode { get; set; } = default!;
    public string Key { get; set; } = default!;
    public string Value { get; set; } = string.Empty;
}
