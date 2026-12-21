using Base.Contracts.DTO;
using Domain;

namespace DTO.Web.Mappers;

public class ManualEmailDtoMapper : IMapper<ManualEmailDto, ManualEmailRequest>
{
    public ManualEmailDto? Map(ManualEmailRequest? entity)
    {
        return entity == null
            ? null
            : new ManualEmailDto
            {
                MessageId = entity.MessageId,
                ClientId = entity.ClientId,
                SenderId = entity.SenderId,
                ReplyTo = entity.ReplyTo,
                Recipient = entity.Recipient,
                LanguageCode = entity.LanguageCode,
                SubjectFromTemplate = entity.SubjectTemplateId is not null,
                SubjectTemplateId = entity.SubjectTemplateId,
                Subject = entity.Subject,
                BodyFromTemplate = entity.BodyTemplateId is not null,
                BodyTemplateId = entity.BodyTemplateId,
                Body = entity.Body
            };
    }

    public IEnumerable<ManualEmailDto>? Map(IEnumerable<ManualEmailRequest>? entities)
    {
        return entities?.Select(Map).OfType<ManualEmailDto>().ToList();
    }

    // Only the chosen mode of subject and body is kept, so a hidden field never leaks into the request.
    public ManualEmailRequest? Map(ManualEmailDto? entity)
    {
        return entity == null
            ? null
            : new ManualEmailRequest
            {
                MessageId = entity.MessageId ?? string.Empty,
                ClientId = entity.ClientId,
                SenderId = entity.SenderId,
                ReplyTo = entity.ReplyTo,
                Recipient = entity.Recipient ?? string.Empty,
                LanguageCode = entity.LanguageCode ?? string.Empty,
                SubjectTemplateId = entity.SubjectFromTemplate ? entity.SubjectTemplateId : null,
                Subject = entity.SubjectFromTemplate ? null : entity.Subject,
                BodyTemplateId = entity.BodyFromTemplate ? entity.BodyTemplateId : null,
                Body = entity.BodyFromTemplate ? null : entity.Body
            };
    }

    public IEnumerable<ManualEmailRequest>? Map(IEnumerable<ManualEmailDto>? entities)
    {
        return entities?.Select(Map).OfType<ManualEmailRequest>().ToList();
    }
}
