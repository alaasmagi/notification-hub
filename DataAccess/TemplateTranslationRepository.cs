using Base.DataAccess.EF;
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
}
