namespace DTO.Web;

public class ManualEmailOptionsDto
{
    public List<ClientDto> Clients { get; set; } = [];
    public List<EmailSenderDto> Senders { get; set; } = [];
    public List<ManualTemplateOptionDto> Templates { get; set; } = [];
}

public class ManualTemplateOptionDto
{
    public Guid TemplateId { get; set; }
    public Guid ClientId { get; set; }
    public string NotificationTypeKey { get; set; } = default!;
    public string Tenant { get; set; } = string.Empty;
    public List<string> Languages { get; set; } = [];
}
