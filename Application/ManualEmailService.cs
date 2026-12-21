using Base.Contracts.DTO;
using Base.DTO;
using Contracts.Application;
using Contracts.DataAccess;
using Contracts.External;
using Contracts.External.Models;
using Domain;
using Microsoft.Extensions.Logging;

namespace Application;

/// <summary>Renders and sends admin-written emails right away and records them as deliveries.</summary>
public class ManualEmailService : IManualEmailService
{
    private readonly IClientRepository _clientRepository;
    private readonly IEmailSenderRepository _emailSenderRepository;
    private readonly INotificationTypeRepository _notificationTypeRepository;
    private readonly ITemplateRepository _templateRepository;
    private readonly ITemplateTranslationRepository _templateTranslationRepository;
    private readonly IDeliveryRepository _deliveryRepository;
    private readonly IAppUow _uow;
    private readonly IEmailTemplateRenderer _templateRenderer;
    private readonly IEmailSender _emailSender;
    private readonly ILogger<ManualEmailService> _logger;

    public ManualEmailService(
        IClientRepository clientRepository,
        IEmailSenderRepository emailSenderRepository,
        INotificationTypeRepository notificationTypeRepository,
        ITemplateRepository templateRepository,
        ITemplateTranslationRepository templateTranslationRepository,
        IDeliveryRepository deliveryRepository,
        IAppUow uow,
        IEmailTemplateRenderer templateRenderer,
        IEmailSender emailSender,
        ILogger<ManualEmailService> logger)
    {
        _clientRepository = clientRepository;
        _emailSenderRepository = emailSenderRepository;
        _notificationTypeRepository = notificationTypeRepository;
        _templateRepository = templateRepository;
        _templateTranslationRepository = templateTranslationRepository;
        _deliveryRepository = deliveryRepository;
        _uow = uow;
        _templateRenderer = templateRenderer;
        _emailSender = emailSender;
        _logger = logger;
    }

    public async Task<ManualEmailOptions> GetOptionsAsync()
    {
        var clients = (await _clientRepository.GetAllForAdminAsync()).Where(x => x.IsActive).ToList();
        var clientIds = clients.Select(x => x.Id).ToHashSet();
        var types = (await _notificationTypeRepository.GetAllForAdminAsync())
            .Where(x => x.IsActive && x.IsManual && clientIds.Contains(x.ClientId))
            .ToDictionary(x => x.Id);

        var templates = new List<ManualTemplateOption>();
        foreach (var template in (await _templateRepository.GetAllForAdminAsync())
                     .Where(x => x.IsActive && x.Channel == EChannel.Email && types.ContainsKey(x.NotificationTypeId)))
        {
            var type = types[template.NotificationTypeId];
            var languages = (await _templateTranslationRepository.GetByTemplateAsync(template.Id))
                .Where(x => !string.IsNullOrWhiteSpace(x.Value))
                .Select(x => x.LanguageCode)
                .Append(TemplateTexts.DefaultLanguageCode)
                .Distinct()
                .Order()
                .ToList();
            templates.Add(new ManualTemplateOption
            {
                TemplateId = template.Id,
                ClientId = type.ClientId,
                NotificationTypeKey = type.Key,
                Tenant = template.Tenant,
                Languages = languages
            });
        }

        return new ManualEmailOptions
        {
            Clients = clients.OrderBy(x => x.Source).ToList(),
            Senders = (await _emailSenderRepository.GetAllForAdminAsync())
                .Where(x => x.IsActive && clientIds.Contains(x.ClientId))
                .OrderBy(x => x.Tenant).ThenBy(x => x.FromAddress)
                .ToList(),
            Templates = templates.OrderBy(x => x.NotificationTypeKey).ThenBy(x => x.Tenant).ToList()
        };
    }

    public async Task<IMethodResponse<ManualEmailPreview>> PreviewAsync(ManualEmailRequest request,
        CancellationToken cancellationToken = default)
    {
        return await ResolveAsync(request, cancellationToken);
    }

    public async Task<IMethodResponse<EmailDispatchResult>> SendAsync(ManualEmailRequest request,
        CancellationToken cancellationToken = default)
    {
        var resolved = await ResolveAsync(request, cancellationToken);
        if (!resolved.Successful)
        {
            return MethodResponse<EmailDispatchResult>.Failure(resolved.Error!);
        }
        var preview = resolved.Value!;

        var delivery = await _deliveryRepository.GetByMessageIdAsync(request.MessageId, EChannel.Email, cancellationToken);
        if (delivery?.Status == EDeliveryStatus.Sent)
        {
            return Result(EmailDispatchOutcome.AlreadySent, delivery.Id);
        }
        if (delivery is null)
        {
            var created = await _deliveryRepository.CreateAsync(new Delivery
            {
                MessageId = request.MessageId,
                Source = preview.Source,
                Tenant = preview.Tenant,
                NotificationType = preview.NotificationType,
                Channel = EChannel.Email,
                Recipient = preview.Recipient,
                Status = EDeliveryStatus.Pending,
                SentByUserId = request.SentByUserId,
                SentByEmail = request.SentByEmail
            });
            if (!created.Successful || created.Value is null)
            {
                return MethodResponse<EmailDispatchResult>.Failure(created.Error ?? new Error("DELIVERY_NOT_STAGED", "Could not record the delivery."));
            }
            // Commit before sending so a double submit with the same message id is stopped by the unique index.
            if (!await _uow.TrySaveDeliveryAsync(cancellationToken))
            {
                var existing = await _deliveryRepository.GetByMessageIdAsync(request.MessageId, EChannel.Email, cancellationToken);
                return Result(EmailDispatchOutcome.AlreadySent, existing?.Id);
            }
            delivery = created.Value;
        }

        var sendResult = await _emailSender.SendAsync(
            new OutboundEmailMessage
            {
                FromAddress = preview.FromAddress,
                FromDisplayName = preview.FromDisplayName,
                ReplyTo = preview.ReplyTo,
                ToEmail = preview.Recipient,
                Subject = preview.Subject,
                HtmlBody = preview.BodyIsHtml ? preview.Body : null,
                TextBody = preview.BodyIsHtml ? null : preview.Body,
                CorrelationId = request.MessageId
            },
            cancellationToken);

        if (sendResult.Successful)
        {
            _logger.LogInformation(
                "Manual delivery sent. DeliveryId: {DeliveryId}, MessageId: {MessageId}, Source: {Source}, SentBy: {SentBy}",
                delivery.Id, request.MessageId, preview.Source, request.SentByUserId);
            return await SaveStatusAsync(delivery, EDeliveryStatus.Sent, preview.Subject, null, DateTime.UtcNow, EmailDispatchOutcome.Sent);
        }

        var outcome = sendResult.Transient ? EmailDispatchOutcome.TransientFailure : EmailDispatchOutcome.PermanentFailure;
        _logger.LogError(
            "Manual delivery send failed ({Outcome}). DeliveryId: {DeliveryId}, MessageId: {MessageId}, Source: {Source}",
            outcome, delivery.Id, request.MessageId, preview.Source);
        return await SaveStatusAsync(delivery, EDeliveryStatus.Failed, preview.Subject,
            sendResult.ErrorMessage ?? "Email send failed.", null, outcome);
    }

    private async Task<IMethodResponse<ManualEmailPreview>> ResolveAsync(ManualEmailRequest request,
        CancellationToken cancellationToken)
    {
        var invalid = request.Validate();
        if (invalid.Count > 0)
        {
            return Failure(invalid[0].Field, invalid[0].Message);
        }

        var client = await _clientRepository.GetForAdminAsync(request.ClientId);
        if (client is not { IsActive: true })
        {
            return Failure(nameof(request.ClientId), "Choose an active client.");
        }

        var clientSenders = (await _emailSenderRepository.GetAllForAdminAsync())
            .Where(x => x.IsActive && x.ClientId == client.Id)
            .ToList();
        var sender = clientSenders.FirstOrDefault(x => x.Id == request.SenderId);
        if (sender is null)
        {
            return Failure(nameof(request.SenderId), "Choose an active sender of this client.");
        }

        var replyTo = string.IsNullOrWhiteSpace(request.ReplyTo) ? null : request.ReplyTo.Trim();
        if (replyTo is not null && !clientSenders.Any(x => string.Equals(x.ReplyTo, replyTo, StringComparison.OrdinalIgnoreCase)))
        {
            return Failure(nameof(request.ReplyTo), "Choose a Reply-To address of this client's senders.");
        }

        var subjectTemplate = await GetManualTemplateAsync(request.SubjectTemplateId, client.Id);
        if (request.SubjectTemplateId is not null && subjectTemplate is null)
        {
            return Failure(nameof(request.SubjectTemplateId), "Choose an active manual template of this client.");
        }
        var bodyTemplate = await GetManualTemplateAsync(request.BodyTemplateId, client.Id);
        if (request.BodyTemplateId is not null && bodyTemplate is null)
        {
            return Failure(nameof(request.BodyTemplateId), "Choose an active manual template of this client.");
        }

        var languageCode = TemplateTranslation.NormalizeLanguageCode(request.LanguageCode);
        var branding = new EmailBranding
        {
            Tenant = sender.Tenant,
            FromAddress = sender.FromAddress,
            DisplayName = sender.DisplayName,
            ReplyTo = replyTo
        };

        var subject = request.Subject?.Trim() ?? string.Empty;
        if (subjectTemplate is not null)
        {
            var rendered = await RenderAsync(subjectTemplate.Value.Template, languageCode, branding, cancellationToken);
            if (rendered is null)
            {
                return Failure(nameof(request.SubjectTemplateId), "The subject template could not be rendered. Check that it has an en value for every key.");
            }
            subject = rendered.Subject;
        }

        var body = request.Body ?? string.Empty;
        if (bodyTemplate is not null)
        {
            var rendered = await RenderAsync(bodyTemplate.Value.Template, languageCode, branding, cancellationToken);
            if (rendered is null)
            {
                return Failure(nameof(request.BodyTemplateId), "The body template could not be rendered. Check that it has an en value for every key.");
            }
            body = rendered.HtmlBody;
        }

        return MethodResponse<ManualEmailPreview>.Success(new ManualEmailPreview
        {
            FromAddress = sender.FromAddress,
            FromDisplayName = sender.DisplayName,
            ReplyTo = replyTo,
            Recipient = request.Recipient.Trim(),
            Subject = subject,
            Body = body,
            BodyIsHtml = request.BodyIsHtml,
            LanguageCode = languageCode,
            NotificationType = bodyTemplate?.TypeKey ?? subjectTemplate?.TypeKey ?? ManualEmailRequest.DefaultNotificationType,
            Source = client.Source,
            Tenant = sender.Tenant
        });
    }

    private async Task<(Template Template, string TypeKey)?> GetManualTemplateAsync(Guid? templateId, Guid clientId)
    {
        if (templateId is null)
        {
            return null;
        }

        var template = await _templateRepository.GetForAdminAsync(templateId.Value);
        if (template is not { IsActive: true, Channel: EChannel.Email })
        {
            return null;
        }

        var type = await _notificationTypeRepository.GetForAdminAsync(template.NotificationTypeId);
        return type is { IsActive: true, IsManual: true } && type.ClientId == clientId
            ? (template, type.Key)
            : null;
    }

    private async Task<RenderedEmailTemplate?> RenderAsync(Template template, string languageCode, EmailBranding branding,
        CancellationToken cancellationToken)
    {
        // Manual templates have no producer, so there is no command content to fill.
        var content = new TemplateContent();
        try
        {
            return await _templateRenderer.RenderAsync(
                template,
                new EmailTemplateModel
                {
                    Content = content,
                    Branding = branding,
                    Fmt = new LocaleFormatter(languageCode),
                    Locale = languageCode,
                    Texts = new TemplateTexts(await _templateTranslationRepository.GetByTemplateAsync(template.Id), languageCode, content)
                },
                cancellationToken);
        }
        catch (Exception exception)
        {
            _logger.LogWarning("Manual template render failed ({ExceptionType}). TemplateId: {TemplateId}",
                exception.GetType().Name, template.Id);
            return null;
        }
    }

    private async Task<IMethodResponse<EmailDispatchResult>> SaveStatusAsync(Delivery delivery, EDeliveryStatus status,
        string? title, string? error, DateTime? sentAt, EmailDispatchOutcome outcome)
    {
        delivery.Status = status;
        delivery.Title = title;
        delivery.Error = error;
        delivery.SentAt = sentAt;
        var response = await _deliveryRepository.UpdateAsync(delivery.Id, delivery, null, Guid.Empty);
        if (!response.Successful)
        {
            _logger.LogError("Could not update manual delivery status. DeliveryId: {DeliveryId}", delivery.Id);
            return Result(EmailDispatchOutcome.PermanentFailure, delivery.Id, response.Error?.Message);
        }
        await _uow.SaveChangesAsync();
        return Result(outcome, delivery.Id, error);
    }

    private static IMethodResponse<EmailDispatchResult> Result(EmailDispatchOutcome outcome, Guid? deliveryId, string? error = null)
        => MethodResponse<EmailDispatchResult>.Success(EmailDispatchResult.From(outcome, deliveryId, error));

    private static IMethodResponse<ManualEmailPreview> Failure(string field, string message)
        => MethodResponse<ManualEmailPreview>.Failure(new Error(field, message));
}
