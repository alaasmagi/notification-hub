using Base.Contracts.DTO;
using Base.DataAccess.EF;
using Base.DTO;
using Contracts.DataAccess;
using DataAccess.Context;
using Domain;
using DTO.DataAccess;
using DTO.DataAccess.Mappers;
using Microsoft.EntityFrameworkCore;

namespace DataAccess;

public class TemplateTranslationRepository
    : BaseRepository<TemplateTranslation, TemplateTranslationEntity, TemplateTranslationEntityMapper>, ITemplateTranslationRepository
{
    private readonly AppDbContext _context;
    private readonly TemplateTranslationEntityMapper _mapper;

    public TemplateTranslationRepository(AppDbContext context, TemplateTranslationEntityMapper mapper) : base(context, mapper)
    {
        _context = context;
        _mapper = mapper;
    }

    public async Task<IReadOnlyList<TemplateTranslation>> GetByTemplateAsync(Guid templateId)
    {
        var entities = await _context.TemplateTranslations.AsNoTracking()
            .Where(x => x.TemplateId == templateId)
            .OrderBy(x => x.Key).ThenBy(x => x.LanguageCode)
            .ToListAsync();
        return _mapper.Map(entities)?.ToList() ?? [];
    }

    public async Task<IMethodResponse<int>> SyncForTemplateAsync(Guid templateId, IReadOnlyList<TemplateTranslation> translations)
    {
        var (created, updated, removed) = TemplateTranslation.Diff(await GetByTemplateAsync(templateId), translations);
        foreach (var translation in created)
        {
            translation.TemplateId = templateId;
            var response = await CreateAsync(translation, Guid.Empty);
            if (!response.Successful)
            {
                return MethodResponse<int>.Failure(response.Error!);
            }
        }
        foreach (var translation in updated)
        {
            var response = await UpdateAsync(translation.Id, translation, null, Guid.Empty);
            if (!response.Successful)
            {
                return MethodResponse<int>.Failure(response.Error!);
            }
        }
        foreach (var translation in removed)
        {
            var response = await RemoveAsync(translation.Id, null, Guid.Empty);
            if (!response.Successful)
            {
                return MethodResponse<int>.Failure(response.Error!);
            }
        }

        return MethodResponse<int>.Success(created.Count + updated.Count + removed.Count);
    }
}
