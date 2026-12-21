using Base.Contracts.DTO;
using Domain;

namespace DTO.Web.Mappers;

public class ManualEmailPreviewDtoMapper : IMapper<ManualEmailPreviewDto, ManualEmailPreview>
{
    public ManualEmailPreviewDto? Map(ManualEmailPreview? entity)
    {
        return entity == null
            ? null
            : new ManualEmailPreviewDto
            {
                FromAddress = entity.FromAddress,
                FromDisplayName = entity.FromDisplayName,
                ReplyTo = entity.ReplyTo,
                Recipient = entity.Recipient,
                Subject = entity.Subject,
                Body = entity.Body,
                BodyIsHtml = entity.BodyIsHtml,
                LanguageCode = entity.LanguageCode,
                NotificationType = entity.NotificationType
            };
    }

    public IEnumerable<ManualEmailPreviewDto>? Map(IEnumerable<ManualEmailPreview>? entities)
    {
        return entities?.Select(Map).OfType<ManualEmailPreviewDto>().ToList();
    }

    public ManualEmailPreview? Map(ManualEmailPreviewDto? entity)
    {
        return entity == null
            ? null
            : new ManualEmailPreview
            {
                FromAddress = entity.FromAddress,
                FromDisplayName = entity.FromDisplayName,
                ReplyTo = entity.ReplyTo,
                Recipient = entity.Recipient,
                Subject = entity.Subject,
                Body = entity.Body,
                BodyIsHtml = entity.BodyIsHtml,
                LanguageCode = entity.LanguageCode,
                NotificationType = entity.NotificationType
            };
    }

    public IEnumerable<ManualEmailPreview>? Map(IEnumerable<ManualEmailPreviewDto>? entities)
    {
        return entities?.Select(Map).OfType<ManualEmailPreview>().ToList();
    }
}
