using System.Dynamic;
using System.Security.Cryptography;
using System.Text;
using Contracts.External;
using Contracts.External.Models;
using Domain;
using RazorLight;

namespace External.RazorLight;

public class RazorEmailTemplateRenderer : IEmailTemplateRenderer
{
    private readonly RazorLightEngine _engine;
    private readonly EmailTemplateContentMapper _contentMapper = new();

    public RazorEmailTemplateRenderer()
    {
        _engine = new RazorLightEngineBuilder()
            .UseMemoryCachingProvider()
            .Build();
    }

    public async Task<RenderedEmailTemplate> RenderAsync(
        Template template,
        EmailTemplateModel model,
        CancellationToken cancellationToken = default)
    {
        var content = _contentMapper.Map(model.Content)!;

        dynamic viewBag = new ExpandoObject();
        viewBag.Fmt = model.Fmt;
        viewBag.Branding = model.Branding;
        viewBag.Locale = model.Locale;
        viewBag.T = model.Texts;

        var subject = await _engine.CompileRenderStringAsync(
            BuildTemplateKey(template, "subject", template.Title),
            template.Title,
            content,
            (ExpandoObject)viewBag);

        var htmlBody = await _engine.CompileRenderStringAsync(
            BuildTemplateKey(template, "body", template.Body),
            template.Body,
            content,
            (ExpandoObject)viewBag);

        return new RenderedEmailTemplate
        {
            Subject = subject.Trim(),
            HtmlBody = htmlBody
        };
    }

    private static string BuildTemplateKey(
        Template template,
        string part,
        string content)
    {
        var contentHash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(content)));

        return $"email-template:{template.Id}:{part}:{contentHash}";
    }
}
