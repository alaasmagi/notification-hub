using System.Net.Mail;

namespace Domain;

/// <summary>An email an admin sends by hand: subject and body each come from a manual template or are typed in.</summary>
public class ManualEmailRequest
{
    public const string DefaultNotificationType = "manual";

    public string MessageId { get; set; } = default!;
    public Guid ClientId { get; set; }
    public Guid SenderId { get; set; }
    public string? ReplyTo { get; set; }
    public string Recipient { get; set; } = default!;
    public string LanguageCode { get; set; } = TemplateTexts.DefaultLanguageCode;
    public Guid? SubjectTemplateId { get; set; }
    public string? Subject { get; set; }
    public Guid? BodyTemplateId { get; set; }
    public string? Body { get; set; }
    public string? SentByUserId { get; set; }
    public string? SentByEmail { get; set; }

    public bool BodyIsHtml => BodyTemplateId is not null;

    public IReadOnlyList<(string Field, string Message)> Validate()
    {
        var errors = new List<(string Field, string Message)>();
        if (!Guid.TryParse(MessageId, out _))
        {
            errors.Add((nameof(MessageId), "Reload the page to start a new email."));
        }
        if (ClientId == Guid.Empty)
        {
            errors.Add((nameof(ClientId), "Choose a client."));
        }
        if (SenderId == Guid.Empty)
        {
            errors.Add((nameof(SenderId), "Choose a sender."));
        }
        if (!IsSingleAddress(Recipient))
        {
            errors.Add((nameof(Recipient), "Enter one email address, like name@example.com."));
        }
        if (!TemplateTranslation.IsValidLanguageCode(LanguageCode))
        {
            errors.Add((nameof(LanguageCode), "Choose a language."));
        }
        if (SubjectTemplateId is null && string.IsNullOrWhiteSpace(Subject))
        {
            errors.Add((nameof(Subject), "Choose a subject template or write a subject."));
        }
        if (BodyTemplateId is null && string.IsNullOrWhiteSpace(Body))
        {
            errors.Add((nameof(Body), "Choose a body template or write a message."));
        }

        return errors;
    }

    private static bool IsSingleAddress(string? value)
    {
        return !string.IsNullOrWhiteSpace(value)
               && MailAddress.TryCreate(value.Trim(), out var address)
               && address.Address == value.Trim()
               && string.IsNullOrEmpty(address.DisplayName);
    }
}
