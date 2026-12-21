using System.ComponentModel.DataAnnotations;
using Base.Domain;

namespace DTO.DataAccess;

public class TemplateTranslationEntity : BaseEntityWithMeta
{
    public Guid TemplateId { get; set; }
    [Required]
    [MaxLength(10)]
    public string LanguageCode { get; set; } = default!;
    [Required]
    [MaxLength(128)]
    public string Key { get; set; } = default!;
    [Required]
    [MaxLength(4096)]
    public string Value { get; set; } = string.Empty;
}
