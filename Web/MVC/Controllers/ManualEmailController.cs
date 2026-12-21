using Contracts.Application;
using Domain;
using DTO.Web;
using DTO.Web.Mappers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Web.MVC.Models;

namespace Web.MVC.Controllers;

[Authorize]
public class ManualEmailController : Controller
{
    private readonly IManualEmailService _manualEmailService;
    private readonly ManualEmailDtoMapper _mapper = new();
    private readonly ManualEmailPreviewDtoMapper _previewMapper = new();
    private readonly ManualEmailOptionsDtoMapper _optionsMapper = new();

    public ManualEmailController(IManualEmailService manualEmailService)
    {
        _manualEmailService = manualEmailService;
    }

    public async Task<IActionResult> Index()
    {
        return View(await PageAsync(new ManualEmailDto { MessageId = Guid.NewGuid().ToString() }));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Preview([Bind(Prefix = "Form")] ManualEmailDto form, CancellationToken cancellationToken)
    {
        var request = ToRequest(form);
        var invalid = request.Validate();
        if (invalid.Count > 0)
        {
            return Json(new { errors = invalid.ToDictionary(x => x.Field, x => x.Message) });
        }

        var response = await _manualEmailService.PreviewAsync(request, cancellationToken);
        return response.Successful
            ? Json(new { preview = _previewMapper.Map(response.Value) })
            : Json(new { errors = new Dictionary<string, string> { [response.Error!.Code] = response.Error.Message } });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Send([Bind(Prefix = "Form")] ManualEmailDto form, CancellationToken cancellationToken)
    {
        var request = ToRequest(form);
        foreach (var (field, message) in request.Validate())
        {
            ModelState.AddModelError($"Form.{field}", message);
        }
        if (ModelState.ErrorCount > 0)
        {
            return View(nameof(Index), await PageAsync(form));
        }

        var response = await _manualEmailService.SendAsync(request, cancellationToken);
        if (!response.Successful)
        {
            ModelState.AddModelError($"Form.{response.Error!.Code}", response.Error.Message);
            return View(nameof(Index), await PageAsync(form));
        }

        var result = response.Value!;
        // A new message id lets the admin send another email from the same form; after a failure the same id retries the delivery.
        if (result.Outcome is EmailDispatchOutcome.Sent or EmailDispatchOutcome.AlreadySent)
        {
            form.MessageId = Guid.NewGuid().ToString();
            ModelState.Remove("Form.MessageId");
        }

        var page = await PageAsync(form);
        page.Result = new ManualEmailResult
        {
            Outcome = result.Outcome,
            DeliveryId = result.DeliveryId,
            Recipient = request.Recipient.Trim(),
            SentByEmail = request.SentByEmail,
            Error = result.Error
        };
        return View(nameof(Index), page);
    }

    private ManualEmailRequest ToRequest(ManualEmailDto form)
    {
        var request = _mapper.Map(form)!;
        request.SentByUserId = User.FindFirst("sub")?.Value;
        request.SentByEmail = User.FindFirst("email")?.Value ?? User.Identity?.Name;
        return request;
    }

    private async Task<ManualEmailPage> PageAsync(ManualEmailDto form)
    {
        return new ManualEmailPage
        {
            Form = form,
            Options = _optionsMapper.Map(await _manualEmailService.GetOptionsAsync())!
        };
    }
}
