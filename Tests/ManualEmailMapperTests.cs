using Domain;
using DTO.Web;
using DTO.Web.Mappers;
using Xunit;

namespace Tests;

public class ManualEmailMapperTests
{
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void FormMapping_KeepsOnlyTheChosenSourceOfSubjectAndBody(bool subjectFromTemplate, bool bodyFromTemplate)
    {
        var templateId = Guid.NewGuid();
        var request = new ManualEmailDtoMapper().Map(new ManualEmailDto
        {
            MessageId = "id", ClientId = Guid.NewGuid(), SenderId = Guid.NewGuid(), Recipient = "mari@example.com", LanguageCode = "et",
            SubjectFromTemplate = subjectFromTemplate, SubjectTemplateId = templateId, Subject = "Typed",
            BodyFromTemplate = bodyFromTemplate, BodyTemplateId = templateId, Body = "Typed body"
        })!;

        Assert.Equal(subjectFromTemplate ? templateId : null, request.SubjectTemplateId);
        Assert.Equal(subjectFromTemplate ? null : "Typed", request.Subject);
        Assert.Equal(bodyFromTemplate ? templateId : null, request.BodyTemplateId);
        Assert.Equal(bodyFromTemplate ? null : "Typed body", request.Body);
        Assert.Equal(bodyFromTemplate, request.BodyIsHtml);
    }

    [Fact]
    public void FormMapping_TreatsMissingTextAsEmpty()
    {
        var request = new ManualEmailDtoMapper().Map(new ManualEmailDto())!;
        Assert.Equal((string.Empty, string.Empty, string.Empty), (request.MessageId, request.Recipient, request.LanguageCode));
    }

    [Fact]
    public void RequestRoundTrip_RestoresModes()
    {
        var mapper = new ManualEmailDtoMapper();
        var original = new ManualEmailRequest
        {
            MessageId = "id", ClientId = Guid.NewGuid(), SenderId = Guid.NewGuid(), ReplyTo = "support@example.com",
            Recipient = "mari@example.com", LanguageCode = "et", SubjectTemplateId = Guid.NewGuid(), Body = "Plain"
        };
        Assert.Equivalent(original, mapper.Map(mapper.Map(original)), strict: true);
    }

    [Fact]
    public void PreviewRoundTrip_KeepsShownFields()
    {
        var mapper = new ManualEmailPreviewDtoMapper();
        var original = new ManualEmailPreview
        {
            FromAddress = "from@example.com", FromDisplayName = "From", ReplyTo = "reply@example.com", Recipient = "to@example.com",
            Subject = "Subject", Body = "<p>Body</p>", BodyIsHtml = true, LanguageCode = "et", NotificationType = "manual.reminder"
        };
        var dto = mapper.Map(original)!;
        Assert.Equivalent(original, mapper.Map(dto), strict: false);
        Assert.Equal((original.Subject, original.BodyIsHtml, original.NotificationType), (dto.Subject, dto.BodyIsHtml, dto.NotificationType));
    }

    [Fact]
    public void OptionsRoundTrip_KeepsClientsSendersAndTemplates()
    {
        var mapper = new ManualEmailOptionsDtoMapper();
        var clientId = Guid.NewGuid();
        var original = new ManualEmailOptions
        {
            Clients = [new Client { Id = clientId, Source = "invoice-service", DisplayName = "Invoice Service" }],
            Senders = [new EmailSender { Id = Guid.NewGuid(), ClientId = clientId, FromAddress = "a@example.com", DisplayName = "A", ReplyTo = "r@example.com" }],
            Templates = [new ManualTemplateOption { TemplateId = Guid.NewGuid(), ClientId = clientId, NotificationTypeKey = "manual.reminder", Tenant = "t", Languages = ["en", "et"] }]
        };
        Assert.Equivalent(original, mapper.Map(mapper.Map(original)), strict: true);
    }
}
