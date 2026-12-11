using OrdreFlow.Frontend.Models;
using OrdreFlow.Frontend.Services;

namespace OrdreFlow.Frontend.Tests;

internal sealed class MemoryOfflineStore : IOfflineStore
{
    private readonly Dictionary<Guid, IReadOnlyList<AccessibleWorkResponse>> work = [];
    private readonly Dictionary<Guid, PendingTimeEntry> pending = [];
    public bool FailWrites { get; set; }

    public Task<IReadOnlyList<AccessibleWorkResponse>?> GetWorkAsync(Guid employeeId) =>
        Task.FromResult(work.GetValueOrDefault(employeeId));

    public Task SaveWorkAsync(Guid employeeId, IReadOnlyList<AccessibleWorkResponse> items)
    {
        work[employeeId] = items.ToArray();
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<PendingTimeEntry>> GetPendingAsync(Guid employeeId) =>
        Task.FromResult<IReadOnlyList<PendingTimeEntry>>(pending.Values.Where(item => item.EmployeeId == employeeId).ToArray());

    public Task SavePendingAsync(PendingTimeEntry entry)
    {
        if (FailWrites) throw new Microsoft.JSInterop.JSException("Storage full");
        pending[entry.Id] = entry;
        return Task.CompletedTask;
    }

    public Task DeletePendingAsync(Guid id)
    {
        pending.Remove(id);
        return Task.CompletedTask;
    }
}
