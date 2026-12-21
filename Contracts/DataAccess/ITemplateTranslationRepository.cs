using Base.Contracts.DataAccess;
using Base.Contracts.DTO;
using Domain;

namespace Contracts.DataAccess;

public interface ITemplateTranslationRepository : IBaseRepository<TemplateTranslation>
{
    Task<IReadOnlyList<TemplateTranslation>> GetByTemplateAsync(Guid templateId);
    Task<IMethodResponse<int>> SyncForTemplateAsync(Guid templateId, IReadOnlyList<TemplateTranslation> translations);
}
