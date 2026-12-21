namespace Domain;

/// <summary>A manual email as the recipient will receive it.</summary>
public class ManualEmailPreview
{
    public string FromAddress { get; init; } = default!;
    public string FromDisplayName { get; init; } = default!;
    public string? ReplyTo { get; init; }
    public string Recipient { get; init; } = default!;
    public string Subject { get; init; } = default!;
    public string Body { get; init; } = default!;
    public bool BodyIsHtml { get; init; }
    public string LanguageCode { get; init; } = default!;
    public string NotificationType { get; init; } = default!;
    public string Source { get; init; } = default!;
    public string Tenant { get; init; } = string.Empty;
}
