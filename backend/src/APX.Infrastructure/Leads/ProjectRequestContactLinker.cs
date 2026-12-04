using APX.Application.Leads;
using APX.Application.Requests;
using Microsoft.Extensions.Logging;

namespace APX.Infrastructure.Leads;

/// <summary>Cada solicitud nueva del formulario web crea o asocia su contacto (origen web_form). Si falla, se registra y la solicitud sigue su curso.</summary>
public sealed class ProjectRequestContactLinker(ContactIntakeService intake, ILeadsRepository repository, ILogger<ProjectRequestContactLinker> logger) : IProjectRequestContactLinker
{
    public async Task LinkAsync(Guid projectRequestId, CancellationToken ct)
    {
        try { await intake.LinkProjectRequestAsync(projectRequestId, ct); }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            repository.Reset();
            logger.LogError(ex, "Could not link project request {ProjectRequestId} to a lead contact.", projectRequestId);
        }
    }
}
