using Base.Contracts.DTO;
using Domain;

namespace DTO.Web.Mappers;

public class TemplateTranslationDtoMapper : IMapper<TemplateTranslationDto, TemplateTranslation>
{
    public TemplateTranslationDto? Map(TemplateTranslation? entity)
    {
        return entity == null
            ? null
            : new TemplateTranslationDto
            {
                LanguageCode = entity.LanguageCode,
                Key = entity.Key,
                Value = entity.Value
            };
    }

    public IEnumerable<TemplateTranslationDto>? Map(IEnumerable<TemplateTranslation>? entities)
    {
        return entities?.Select(Map).OfType<TemplateTranslationDto>().ToList();
    }

    public TemplateTranslation? Map(TemplateTranslationDto? entity)
    {
        return entity == null
            ? null
            : new TemplateTranslation
            {
                LanguageCode = entity.LanguageCode,
                Key = entity.Key,
                Value = entity.Value ?? string.Empty
            };
    }

    public IEnumerable<TemplateTranslation>? Map(IEnumerable<TemplateTranslationDto>? entities)
    {
        return entities?.Select(Map).OfType<TemplateTranslation>().ToList();
    }
}
