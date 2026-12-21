using Base.Contracts.DTO;
using Domain;

namespace Contracts.Application;

public interface IManualEmailService
{
    Task<ManualEmailOptions> GetOptionsAsync();

    Task<IMethodResponse<ManualEmailPreview>> PreviewAsync(ManualEmailRequest request,
        CancellationToken cancellationToken = default);

    Task<IMethodResponse<EmailDispatchResult>> SendAsync(ManualEmailRequest request,
        CancellationToken cancellationToken = default);
}
