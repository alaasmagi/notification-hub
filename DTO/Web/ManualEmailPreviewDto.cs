namespace DTO.Web;

public class ManualEmailPreviewDto
{
    public string FromAddress { get; set; } = default!;
    public string FromDisplayName { get; set; } = default!;
    public string? ReplyTo { get; set; }
    public string Recipient { get; set; } = default!;
    public string Subject { get; set; } = default!;
    public string Body { get; set; } = default!;
    public bool BodyIsHtml { get; set; }
    public string LanguageCode { get; set; } = default!;
    public string NotificationType { get; set; } = default!;
}
