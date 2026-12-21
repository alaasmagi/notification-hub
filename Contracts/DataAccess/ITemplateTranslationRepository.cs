using Base.Contracts.DataAccess;
using Domain;

namespace Contracts.DataAccess;

public interface ITemplateTranslationRepository : IBaseRepository<TemplateTranslation>
{
    Task<IReadOnlyList<TemplateTranslation>> GetByTemplateAsync(Guid templateId);
}
