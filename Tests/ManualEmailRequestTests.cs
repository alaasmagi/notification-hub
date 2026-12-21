using System.Net;
using System.Text.Json;
using Contracts.External.Models;
using Domain;
using External.Brevo;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Tests;

public class ManualEmailRequestTests
{
    [Theory]
    [InlineData("manual.payment-reminder", true)]
    [InlineData("manual.", true)]
    [InlineData("monthly-invoice", false)]
    [InlineData("Manual.reminder", false)]
    [InlineData("invoice.manual", false)]
    public void ManualTypes_AreRecognisedByKeyPrefix(string key, bool manual)
        => Assert.Equal(manual, new NotificationType { Key = key }.IsManual);

    [Fact]
    public void CompleteRequest_IsValid()
        => Assert.Empty(Request().Validate());

    [Theory]
    [InlineData("not-a-guid", "MessageId")]
    [InlineData("recipient:", "Recipient")]
    [InlineData("recipient:a@example.com, b@example.com", "Recipient")]
    [InlineData("recipient:Mari <mari@example.com>", "Recipient")]
    [InlineData("language:Estonian", "LanguageCode")]
    [InlineData("subject:", "Subject")]
    [InlineData("body: ", "Body")]
    [InlineData("client:", "ClientId")]
    [InlineData("sender:", "SenderId")]
    public void MissingOrInvalidField_IsReported(string change, string field)
    {
        var request = Request();
        var (name, value) = change.Contains(':') ? (change[..change.IndexOf(':')], change[(change.IndexOf(':') + 1)..]) : ("message", change);
        switch (name)
        {
            case "message": request.MessageId = value; break;
            case "recipient": request.Recipient = value; break;
            case "language": request.LanguageCode = value; break;
            case "subject": request.Subject = value; break;
            case "body": request.Body = value; break;
            case "client": request.ClientId = Guid.Empty; break;
            case "sender": request.SenderId = Guid.Empty; break;
        }

        Assert.Equal([field], request.Validate().Select(x => x.Field));
    }

    [Fact]
    public void TemplateChoice_ReplacesTypedText()
    {
        var request = Request();
        request.Subject = null;
        request.Body = null;
        request.SubjectTemplateId = Guid.NewGuid();
        request.BodyTemplateId = Guid.NewGuid();

        Assert.Empty(request.Validate());
        Assert.True(request.BodyIsHtml);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Brevo_SendsExactlyOneBodyFormat(bool html)
    {
        var handler = new CapturingHandler();
        var sender = new BrevoEmailSender(new HttpClient(handler),
            Options.Create(new BrevoEmailSenderOptions { ApiKey = "key", BaseUrl = "https://brevo.test/v3" }),
            NullLogger<BrevoEmailSender>.Instance);

        await sender.SendAsync(new OutboundEmailMessage
        {
            FromAddress = "from@example.com", FromDisplayName = "From", ToEmail = "to@example.com", Subject = "Subject",
            HtmlBody = html ? "<p>Hi</p>" : null,
            TextBody = html ? null : "Hi"
        });

        using var json = JsonDocument.Parse(handler.Body!);
        Assert.Equal(html, json.RootElement.TryGetProperty("htmlContent", out _));
        Assert.Equal(!html, json.RootElement.TryGetProperty("textContent", out _));
    }

    private static ManualEmailRequest Request() => new()
    {
        MessageId = Guid.NewGuid().ToString(), ClientId = Guid.NewGuid(), SenderId = Guid.NewGuid(),
        Recipient = "mari@example.com", LanguageCode = "et", Subject = "Makse meeldetuletus", Body = "Tere!"
    };

    private class CapturingHandler : HttpMessageHandler
    {
        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.Created) { Content = new StringContent("""{"messageId":"m"}""") };
        }
    }
}
