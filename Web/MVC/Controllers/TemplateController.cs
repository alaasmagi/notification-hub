using Base.Contracts.DataAccess;
using Contracts.DataAccess;
using Domain;
using DTO.Web;
using DTO.Web.Mappers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Web.MVC.Models;

namespace Web.MVC.Controllers;

[Authorize]
public class TemplateController : Controller
{
    private readonly IClientRepository _clientRepository;
    private readonly INotificationTypeRepository _notificationTypeRepository;
    private readonly ITemplateRepository _templateRepository;
    private readonly ITemplateTranslationRepository _translationRepository;
    private readonly TemplateDtoMapper _mapper = new();
    private readonly TemplateTranslationDtoMapper _translationMapper = new();
    private readonly IBaseUow _uow;

    public TemplateController(
        IClientRepository clientRepository,
        INotificationTypeRepository notificationTypeRepository,
        ITemplateRepository templateRepository,
        ITemplateTranslationRepository translationRepository,
        IBaseUow uow)
    {
        _clientRepository = clientRepository;
        _notificationTypeRepository = notificationTypeRepository;
        _templateRepository = templateRepository;
        _translationRepository = translationRepository;
        _uow = uow;
    }

    public async Task<IActionResult> Index()
    {
        var templates = await _templateRepository.GetAllForAdminAsync();
        var types = (await _notificationTypeRepository.GetAllForAdminAsync()).ToDictionary(x => x.Id);
        var clients = (await _clientRepository.GetAllForAdminAsync()).ToDictionary(x => x.Id, x => x.Source);
        var rows = templates.Select(template => new TemplateIndexRow
        {
            Template = _mapper.Map(template)!,
            ClientSource = clients.GetValueOrDefault(types[template.NotificationTypeId].ClientId, "Unknown"),
            NotificationTypeKey = types[template.NotificationTypeId].Key
        }).ToList();

        return View(rows);
    }

    public async Task<IActionResult> Create()
    {
        await LoadNotificationTypesAsync();
        var template = new TemplateDto { IsActive = true };
        template.Translations = MapTranslations(_mapper.Map(template)!.CompleteTranslations([]));
        return View(template);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(TemplateDto template)
    {
        var translations = CompleteTranslations(template);
        if (!ModelState.IsValid)
        {
            await LoadNotificationTypesAsync();
            return View(template);
        }

        var response = await _templateRepository.CreateAsync(_mapper.Map(template)!);
        if (!response.Successful)
        {
            ModelState.AddModelError(string.Empty, response.Error!.Message);
            await LoadNotificationTypesAsync();
            return View(template);
        }

        var synced = await _translationRepository.SyncForTemplateAsync(response.Value!.Id, translations);
        if (!synced.Successful)
        {
            ModelState.AddModelError(string.Empty, synced.Error!.Message);
            await LoadNotificationTypesAsync();
            return View(template);
        }

        await _uow.SaveChangesAsync();

        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(Guid id)
    {
        var domain = await _templateRepository.GetForAdminAsync(id);
        if (domain is null)
        {
            return NotFound();
        }

        var template = _mapper.Map(domain)!;
        template.Translations = MapTranslations(
            domain.CompleteTranslations(await _translationRepository.GetByTemplateAsync(id)));
        await LoadNotificationTypesAsync();
        return View(template);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Guid id, TemplateDto template)
    {
        if (id != template.Id)
        {
            return BadRequest();
        }

        var translations = CompleteTranslations(template);
        if (!ModelState.IsValid)
        {
            await LoadNotificationTypesAsync();
            return View(template);
        }

        var response = await _templateRepository.UpdateAsync(id, _mapper.Map(template)!, null, Guid.Empty);
        if (!response.Successful)
        {
            ModelState.AddModelError(string.Empty, response.Error!.Message);
            await LoadNotificationTypesAsync();
            return View(template);
        }

        var synced = await _translationRepository.SyncForTemplateAsync(id, translations);
        if (!synced.Successful)
        {
            ModelState.AddModelError(string.Empty, synced.Error!.Message);
            await LoadNotificationTypesAsync();
            return View(template);
        }

        await _uow.SaveChangesAsync();

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id)
    {
        try
        {
            var response = await _templateRepository.RemoveAsync(id, null, Guid.Empty);
            if (response.Successful)
            {
                await _uow.SaveChangesAsync();
            }

            TempData[response.Successful ? "SuccessMessage" : "ErrorMessage"] = response.Successful
                ? "Template deleted."
                : response.Error!.Message;
        }
        catch (DbUpdateException)
        {
            TempData["ErrorMessage"] = "Template could not be deleted.";
        }

        return RedirectToAction(nameof(Index));
    }

    // Rebuilds the grid from the posted markup and values; an empty en value or an invalid language blocks the save.
    private IReadOnlyList<TemplateTranslation> CompleteTranslations(TemplateDto template)
    {
        var posted = _translationMapper.Map(template.Translations)!.ToList();
        foreach (var language in posted.Select(x => x.LanguageCode).Distinct()
                     .Where(x => !TemplateTranslation.IsValidLanguageCode(x)))
        {
            ModelState.AddModelError(string.Empty, $"'{language}' is not a valid language code. Use a code like et or pt-br.");
        }

        var translations = _mapper.Map(template)!.CompleteTranslations(
            posted.Where(x => TemplateTranslation.IsValidLanguageCode(x.LanguageCode)));
        template.Translations = MapTranslations(translations);

        var missingDefault = Template.GetKeysMissingValue(translations, TemplateTexts.DefaultLanguageCode);
        if (missingDefault.Count > 0)
        {
            ViewData["MissingDefaultKeys"] = missingDefault;
            ModelState.AddModelError(nameof(TemplateDto.Translations), "Every key needs an en value.");
        }

        return translations;
    }

    private List<TemplateTranslationDto> MapTranslations(IEnumerable<TemplateTranslation> translations)
    {
        return _translationMapper.Map(translations)!.ToList();
    }

    private async Task LoadNotificationTypesAsync()
    {
        var clients = (await _clientRepository.GetAllForAdminAsync())
            .ToDictionary(x => x.Id, x => x.Source);

        ViewBag.NotificationTypes = (await _notificationTypeRepository.GetAllForAdminAsync())
            .Select(x => new NotificationTypeOption
            {
                Id = x.Id,
                ClientSource = clients.GetValueOrDefault(x.ClientId, "Unknown"),
                Key = x.Key
            }).ToList();
    }
}
