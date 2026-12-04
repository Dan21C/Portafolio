using APX.Application.Catalog;
using APX.Application.Common;
namespace APX.Application.Requests;
public interface IProjectRequestRepository
{
    Task<Result<ProjectRequestCreatedDto>> CreateAsync(CreateProjectRequestDto request, ProjectRequestOptions options, CancellationToken ct);
    Task<PagedResult<AdminProjectRequestListDto>> GetAsync(AdminProjectRequestQuery query, CancellationToken ct);
    Task<AdminProjectRequestDetailDto?> GetByIdAsync(Guid id, CancellationToken ct);
    Task<Result<AdminProjectRequestDetailDto>> UpdateStatusAsync(Guid id, UpdateProjectRequestStatusDto request, Guid adminUserId, CancellationToken ct);
    Task<ProjectRequestNotificationDto?> GetNotificationAsync(Guid id, CancellationToken ct);
}
public interface IProjectRequestNotifier { Task NotifyCreatedAsync(ProjectRequestNotificationDto request, CancellationToken ct); }
/// <summary>Crea o asocia el contacto de leads de una solicitud nueva. Nunca debe hacer fallar la solicitud.</summary>
public interface IProjectRequestContactLinker { Task LinkAsync(Guid projectRequestId, CancellationToken ct); }
