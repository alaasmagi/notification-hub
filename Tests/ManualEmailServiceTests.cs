using Application;
using Base.DTO;
using Contracts.DataAccess;
using Contracts.External;
using Contracts.External.Models;
using Domain;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace Tests;

public class ManualEmailServiceTests
{
    private readonly Client _client = new() { Id = Guid.NewGuid(), Source = "invoice-service", DisplayName = "Invoice Service" };
    private readonly EmailSender _sender;
    private readonly NotificationType _manualType;
    private readonly Template _template;
    private readonly Mock<IClientRepository> _clients = new();
    private readonly Mock<IEmailSenderRepository> _senders = new();
    private readonly Mock<INotificationTypeRepository> _types = new();
    private readonly Mock<ITemplateRepository> _templates = new();
    private readonly Mock<ITemplateTranslationRepository> _translations = new();
    private readonly Mock<IDeliveryRepository> _deliveries = new();
    private readonly Mock<IAppUow> _uow = new();
    private readonly Mock<IEmailTemplateRenderer> _renderer = new();
    private readonly Mock<IEmailSender> _emailSender = new();
    private readonly List<EmailSender> _allSenders = [];
    private OutboundEmailMessage? _sent;
    private Delivery? _saved;
    private EmailTemplateModel? _model;

    public ManualEmailServiceTests()
    {
        _sender = new EmailSender
        {
            Id = Guid.NewGuid(), ClientId = _client.Id, Tenant = "tenant", FromAddress = "arved@example.com",
            DisplayName = "Invoice Service", ReplyTo = "support@example.com"
        };
        _manualType = new NotificationType { Id = Guid.NewGuid(), ClientId = _client.Id, Key = "manual.payment-reminder" };
        _template = new Template { Id = Guid.NewGuid(), NotificationTypeId = _manualType.Id, Channel = EChannel.Email, Title = "t", Body = "b" };
        _allSenders.Add(_sender);

        _clients.Setup(x => x.GetForAdminAsync(_client.Id)).ReturnsAsync(_client);
        _clients.Setup(x => x.GetAllForAdminAsync()).ReturnsAsync(() => [_client]);
        _senders.Setup(x => x.GetAllForAdminAsync()).ReturnsAsync(() => _allSenders);
        _types.Setup(x => x.GetForAdminAsync(_manualType.Id)).ReturnsAsync(_manualType);
        _types.Setup(x => x.GetAllForAdminAsync()).ReturnsAsync(() => [_manualType]);
        _templates.Setup(x => x.GetForAdminAsync(_template.Id)).ReturnsAsync(_template);
        _templates.Setup(x => x.GetAllForAdminAsync()).ReturnsAsync(() => [_template]);
        _translations.Setup(x => x.GetByTemplateAsync(It.IsAny<Guid>())).ReturnsAsync([]);
        _renderer.Setup(x => x.RenderAsync(It.IsAny<Template>(), It.IsAny<EmailTemplateModel>(), It.IsAny<CancellationToken>()))
            .Callback<Template, EmailTemplateModel, CancellationToken>((_, model, _) => _model = model)
            .ReturnsAsync(new RenderedEmailTemplate { Subject = "Rendered subject", HtmlBody = "<p>Rendered</p>" });
        _deliveries.Setup(x => x.CreateAsync(It.IsAny<Delivery>(), It.IsAny<Guid>()))
            .ReturnsAsync((Delivery delivery, Guid _) =>
            {
                delivery.Id = Guid.NewGuid();
                _saved = delivery;
                return MethodResponse<Delivery>.Success(delivery);
            });
        _deliveries.Setup(x => x.UpdateAsync(It.IsAny<Guid>(), It.IsAny<Delivery>(), null, Guid.Empty))
            .ReturnsAsync((Guid _, Delivery delivery, string? _, Guid _) =>
            {
                _saved = delivery;
                return MethodResponse<Delivery>.Success(delivery);
            });
        _uow.Setup(x => x.TrySaveDeliveryAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _emailSender.Setup(x => x.SendAsync(It.IsAny<OutboundEmailMessage>(), It.IsAny<CancellationToken>()))
            .Callback<OutboundEmailMessage, CancellationToken>((message, _) => _sent = message)
            .ReturnsAsync(EmailSendResult.Success());
    }

    [Theory]
    [InlineData(true, true, "Rendered subject", true)]
    [InlineData(true, false, "Rendered subject", false)]
    [InlineData(false, true, "Typed subject", true)]
    [InlineData(false, false, "Typed subject", false)]
    public async Task AllSubjectAndBodyCombinations_Send(bool subjectFromTemplate, bool bodyFromTemplate, string subject, bool html)
    {
        var request = Request();
        if (subjectFromTemplate) { request.SubjectTemplateId = _template.Id; request.Subject = null; }
        if (bodyFromTemplate) { request.BodyTemplateId = _template.Id; request.Body = null; }

        var response = await Service().SendAsync(request);

        Assert.True(response.Successful);
        Assert.Equal(EmailDispatchOutcome.Sent, response.Value!.Outcome);
        Assert.Equal(subject, _sent!.Subject);
        Assert.Equal(html ? "<p>Rendered</p>" : null, _sent.HtmlBody);
        Assert.Equal(html ? null : "Hello,\nplain text.", _sent.TextBody);
        Assert.Equal(subjectFromTemplate || bodyFromTemplate ? "manual.payment-reminder" : "manual", _saved!.NotificationType);
    }

    [Fact]
    public async Task Send_RecordsDeliveryWithSenderIdentityAndAdmin()
    {
        var request = Request();
        var response = await Service().SendAsync(request);

        Assert.Equal(_saved!.Id, response.Value!.DeliveryId);
        Assert.Equal(request.MessageId, _saved.MessageId);
        Assert.Equal("invoice-service", _saved.Source);
        Assert.Equal("tenant", _saved.Tenant);
        Assert.Equal(EChannel.Email, _saved.Channel);
        Assert.Equal("mari@example.com", _saved.Recipient);
        Assert.Equal("Typed subject", _saved.Title);
        Assert.Equal(EDeliveryStatus.Sent, _saved.Status);
        Assert.NotNull(_saved.SentAt);
        Assert.Equal("admin-sub", _saved.SentByUserId);
        Assert.Equal("admin@example.com", _saved.SentByEmail);
        Assert.Equal(("arved@example.com", "Invoice Service", "support@example.com", "mari@example.com", request.MessageId),
            (_sent!.FromAddress, _sent.FromDisplayName, _sent.ReplyTo, _sent.ToEmail, _sent.CorrelationId));
    }

    [Fact]
    public async Task TemplateRender_UsesSenderBrandingLanguageAndTranslations()
    {
        var request = Request();
        request.BodyTemplateId = _template.Id;
        request.LanguageCode = " ET ";
        _translations.Setup(x => x.GetByTemplateAsync(_template.Id)).ReturnsAsync(
            [new TemplateTranslation { TemplateId = _template.Id, LanguageCode = "et", Key = "greeting", Value = "Tere" }]);

        await Service().PreviewAsync(request);

        Assert.Equal("et", _model!.Locale);
        Assert.Equal("Tere", _model.Texts["greeting"]);
        Assert.Equal(("tenant", "arved@example.com", "support@example.com"),
            (_model.Branding.Tenant, _model.Branding.FromAddress, _model.Branding.ReplyTo));
        Assert.Empty(_model.Content.Properties);
    }

    [Fact]
    public async Task Preview_DoesNotRecordOrSend()
    {
        var response = await Service().PreviewAsync(Request());

        Assert.True(response.Successful);
        Assert.Equal(("Typed subject", false, "manual"), (response.Value!.Subject, response.Value.BodyIsHtml, response.Value.NotificationType));
        _deliveries.VerifyNoOtherCalls();
        _emailSender.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData("otherClient", "SenderId")]
    [InlineData("inactive", "SenderId")]
    [InlineData("replyTo", "ReplyTo")]
    [InlineData("notManual", "BodyTemplateId")]
    [InlineData("otherClientTemplate", "BodyTemplateId")]
    [InlineData("recipient", "Recipient")]
    [InlineData("inactiveClient", "ClientId")]
    public async Task InvalidSelection_FailsWithoutRecordingOrSending(string problem, string field)
    {
        var request = Request();
        request.BodyTemplateId = _template.Id;
        switch (problem)
        {
            case "otherClient": _sender.ClientId = Guid.NewGuid(); break;
            case "inactive": _sender.IsActive = false; break;
            case "replyTo": request.ReplyTo = "someone@else.com"; break;
            case "notManual": _manualType.Key = "monthly-invoice"; break;
            case "otherClientTemplate": _manualType.ClientId = Guid.NewGuid(); break;
            case "recipient": request.Recipient = "Mari <mari@example.com>"; break;
            case "inactiveClient": _client.IsActive = false; break;
        }

        var response = await Service().SendAsync(request);

        Assert.False(response.Successful);
        Assert.Equal(field, response.Error!.Code);
        _deliveries.VerifyNoOtherCalls();
        _emailSender.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ReplyTo_IsOptional()
    {
        var request = Request();
        request.ReplyTo = "";
        await Service().SendAsync(request);
        Assert.Null(_sent!.ReplyTo);
    }

    [Fact]
    public async Task RenderFailure_FailsBeforeRecording()
    {
        var request = Request();
        request.SubjectTemplateId = _template.Id;
        _renderer.Setup(x => x.RenderAsync(It.IsAny<Template>(), It.IsAny<EmailTemplateModel>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new KeyNotFoundException("missing"));

        var response = await Service().SendAsync(request);

        Assert.Equal("SubjectTemplateId", response.Error!.Code);
        Assert.Null(_saved);
        _emailSender.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task AlreadySentMessage_IsNotSentAgain()
    {
        var request = Request();
        var existing = new Delivery { Id = Guid.NewGuid(), Status = EDeliveryStatus.Sent };
        _deliveries.Setup(x => x.GetByMessageIdAsync(request.MessageId, EChannel.Email, It.IsAny<CancellationToken>())).ReturnsAsync(existing);

        var response = await Service().SendAsync(request);

        Assert.Equal((EmailDispatchOutcome.AlreadySent, existing.Id), (response.Value!.Outcome, response.Value.DeliveryId));
        _emailSender.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task DoubleSubmitRace_ReportsExistingDelivery()
    {
        var request = Request();
        var existing = new Delivery { Id = Guid.NewGuid(), Status = EDeliveryStatus.Pending };
        _deliveries.SetupSequence(x => x.GetByMessageIdAsync(request.MessageId, EChannel.Email, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Delivery?)null)
            .ReturnsAsync(existing);
        _uow.Setup(x => x.TrySaveDeliveryAsync(It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var response = await Service().SendAsync(request);

        Assert.Equal((EmailDispatchOutcome.AlreadySent, existing.Id), (response.Value!.Outcome, response.Value.DeliveryId));
        _emailSender.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(false, EmailDispatchOutcome.PermanentFailure)]
    [InlineData(true, EmailDispatchOutcome.TransientFailure)]
    public async Task ProviderFailure_StoresFailedDelivery(bool transient, EmailDispatchOutcome expected)
    {
        _emailSender.Setup(x => x.SendAsync(It.IsAny<OutboundEmailMessage>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(EmailSendResult.Failure("Brevo returned 400.", transient));

        var response = await Service().SendAsync(Request());

        Assert.Equal(expected, response.Value!.Outcome);
        Assert.Equal((EDeliveryStatus.Failed, "Brevo returned 400.", (DateTime?)null), (_saved!.Status, _saved.Error, _saved.SentAt));
    }

    [Fact]
    public async Task FailedDelivery_IsRetriedWithSameMessageId()
    {
        var request = Request();
        var failed = new Delivery { Id = Guid.NewGuid(), MessageId = request.MessageId, Status = EDeliveryStatus.Failed, Error = "Old" };
        _deliveries.Setup(x => x.GetByMessageIdAsync(request.MessageId, EChannel.Email, It.IsAny<CancellationToken>())).ReturnsAsync(failed);

        var response = await Service().SendAsync(request);

        Assert.Equal((EmailDispatchOutcome.Sent, failed.Id), (response.Value!.Outcome, response.Value.DeliveryId));
        Assert.Null(_saved!.Error);
        _deliveries.Verify(x => x.CreateAsync(It.IsAny<Delivery>(), It.IsAny<Guid>()), Times.Never);
    }

    [Fact]
    public async Task Options_ListOnlyActiveSendersAndManualTemplatesWithLanguages()
    {
        var eventType = new NotificationType { Id = Guid.NewGuid(), ClientId = _client.Id, Key = "monthly-invoice" };
        var eventTemplate = new Template { Id = Guid.NewGuid(), NotificationTypeId = eventType.Id, Channel = EChannel.Email };
        _types.Setup(x => x.GetAllForAdminAsync()).ReturnsAsync([_manualType, eventType]);
        _templates.Setup(x => x.GetAllForAdminAsync()).ReturnsAsync([_template, eventTemplate]);
        _allSenders.Add(new EmailSender { Id = Guid.NewGuid(), ClientId = _client.Id, IsActive = false, FromAddress = "off@example.com" });
        _translations.Setup(x => x.GetByTemplateAsync(_template.Id)).ReturnsAsync(
        [
            new TemplateTranslation { LanguageCode = "et", Key = "greeting", Value = "Tere" },
            new TemplateTranslation { LanguageCode = "fi", Key = "greeting", Value = "" }
        ]);

        var options = await Service().GetOptionsAsync();

        Assert.Equal([_client.Id], options.Clients.Select(x => x.Id));
        Assert.Equal([_sender.Id], options.Senders.Select(x => x.Id));
        var template = Assert.Single(options.Templates);
        Assert.Equal((_template.Id, _client.Id, "manual.payment-reminder"), (template.TemplateId, template.ClientId, template.NotificationTypeKey));
        Assert.Equal(["en", "et"], template.Languages);
    }

    private ManualEmailService Service() => new(_clients.Object, _senders.Object, _types.Object, _templates.Object,
        _translations.Object, _deliveries.Object, _uow.Object, _renderer.Object, _emailSender.Object,
        NullLogger<ManualEmailService>.Instance);

    private ManualEmailRequest Request() => new()
    {
        MessageId = Guid.NewGuid().ToString(), ClientId = _client.Id, SenderId = _sender.Id, ReplyTo = "support@example.com",
        Recipient = "mari@example.com", LanguageCode = "en", Subject = "Typed subject", Body = "Hello,\nplain text.",
        SentByUserId = "admin-sub", SentByEmail = "admin@example.com"
    };
}
