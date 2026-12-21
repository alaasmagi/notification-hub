using Base.Contracts.DTO;
using Domain;

namespace DTO.Web.Mappers;

public class ManualEmailOptionsDtoMapper : IMapper<ManualEmailOptionsDto, ManualEmailOptions>
{
    private readonly ClientDtoMapper _clientMapper = new();
    private readonly EmailSenderDtoMapper _senderMapper = new();

    public ManualEmailOptionsDto? Map(ManualEmailOptions? entity)
    {
        return entity == null
            ? null
            : new ManualEmailOptionsDto
            {
                Clients = _clientMapper.Map(entity.Clients)!.ToList(),
                Senders = _senderMapper.Map(entity.Senders)!.ToList(),
                Templates = entity.Templates.Select(x => new ManualTemplateOptionDto
                {
                    TemplateId = x.TemplateId,
                    ClientId = x.ClientId,
                    NotificationTypeKey = x.NotificationTypeKey,
                    Tenant = x.Tenant,
                    Languages = x.Languages.ToList()
                }).ToList()
            };
    }

    public IEnumerable<ManualEmailOptionsDto>? Map(IEnumerable<ManualEmailOptions>? entities)
    {
        return entities?.Select(Map).OfType<ManualEmailOptionsDto>().ToList();
    }

    public ManualEmailOptions? Map(ManualEmailOptionsDto? entity)
    {
        return entity == null
            ? null
            : new ManualEmailOptions
            {
                Clients = _clientMapper.Map(entity.Clients)!.ToList(),
                Senders = _senderMapper.Map(entity.Senders)!.ToList(),
                Templates = entity.Templates.Select(x => new ManualTemplateOption
                {
                    TemplateId = x.TemplateId,
                    ClientId = x.ClientId,
                    NotificationTypeKey = x.NotificationTypeKey,
                    Tenant = x.Tenant,
                    Languages = x.Languages.ToList()
                }).ToList()
            };
    }

    public IEnumerable<ManualEmailOptions>? Map(IEnumerable<ManualEmailOptionsDto>? entities)
    {
        return entities?.Select(Map).OfType<ManualEmailOptions>().ToList();
    }
}
