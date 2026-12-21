namespace Domain;

/// <summary>Active clients, senders and manual templates an admin can choose from on the send page.</summary>
public class ManualEmailOptions
{
    public IReadOnlyList<Client> Clients { get; init; } = [];
    public IReadOnlyList<EmailSender> Senders { get; init; } = [];
    public IReadOnlyList<ManualTemplateOption> Templates { get; init; } = [];
}

public class ManualTemplateOption
{
    public Guid TemplateId { get; init; }
    public Guid ClientId { get; init; }
    public string NotificationTypeKey { get; init; } = default!;
    public string Tenant { get; init; } = string.Empty;
    public IReadOnlyList<string> Languages { get; init; } = [];
}
