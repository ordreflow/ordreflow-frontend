using OrdreFlow.Frontend.Models;

namespace OrdreFlow.Frontend.Services;

public interface IOfflineStore
{
    Task<IReadOnlyList<AccessibleWorkResponse>?> GetWorkAsync(Guid employeeId);
    Task SaveWorkAsync(Guid employeeId, IReadOnlyList<AccessibleWorkResponse> items);
    Task<IReadOnlyList<PendingTimeEntry>> GetPendingAsync(Guid employeeId);
    Task SavePendingAsync(PendingTimeEntry entry);
    Task DeletePendingAsync(Guid id);
}
