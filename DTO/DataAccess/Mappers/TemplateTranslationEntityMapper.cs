using Base.Contracts.DTO;
using Domain;

namespace DTO.DataAccess.Mappers;

public class TemplateTranslationEntityMapper : IMapper<TemplateTranslation, TemplateTranslationEntity>
{
    public TemplateTranslation? Map(TemplateTranslationEntity? entity)
    {
        return entity == null
            ? null
            : new TemplateTranslation
            {
                Id = entity.Id,
                TemplateId = entity.TemplateId,
                LanguageCode = entity.LanguageCode,
                Key = entity.Key,
                Value = entity.Value
            };
    }

    public IEnumerable<TemplateTranslation>? Map(IEnumerable<TemplateTranslationEntity>? entities)
    {
        return entities?.Select(Map).OfType<TemplateTranslation>().ToList();
    }

    public TemplateTranslationEntity? Map(TemplateTranslation? entity)
    {
        return entity == null
            ? null
            : new TemplateTranslationEntity
            {
                Id = entity.Id,
                TemplateId = entity.TemplateId,
                LanguageCode = entity.LanguageCode,
                Key = entity.Key,
                Value = entity.Value
            };
    }

    public IEnumerable<TemplateTranslationEntity>? Map(IEnumerable<TemplateTranslation>? entities)
    {
        return entities?.Select(Map).OfType<TemplateTranslationEntity>().ToList();
    }
}
