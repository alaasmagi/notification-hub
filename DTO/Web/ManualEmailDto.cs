namespace DTO.Web;

public class ManualEmailDto
{
    public string? MessageId { get; set; }
    public Guid ClientId { get; set; }
    public Guid SenderId { get; set; }
    public string? ReplyTo { get; set; }
    public string? Recipient { get; set; }
    public string? LanguageCode { get; set; }
    public bool SubjectFromTemplate { get; set; } = true;
    public Guid? SubjectTemplateId { get; set; }
    public string? Subject { get; set; }
    public bool BodyFromTemplate { get; set; } = true;
    public Guid? BodyTemplateId { get; set; }
    public string? Body { get; set; }
}
