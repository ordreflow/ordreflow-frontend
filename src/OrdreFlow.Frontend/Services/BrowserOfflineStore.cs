using Microsoft.JSInterop;
using OrdreFlow.Frontend.Models;

namespace OrdreFlow.Frontend.Services;

public sealed class BrowserOfflineStore(IJSRuntime js) : IOfflineStore
{
    public async Task<IReadOnlyList<AccessibleWorkResponse>?> GetWorkAsync(Guid employeeId) =>
        await js.InvokeAsync<AccessibleWorkResponse[]?>("offlineTime.getWork", employeeId.ToString("D"));

    public Task SaveWorkAsync(Guid employeeId, IReadOnlyList<AccessibleWorkResponse> items) =>
        js.InvokeVoidAsync("offlineTime.saveWork", employeeId.ToString("D"), items).AsTask();

    public async Task<IReadOnlyList<PendingTimeEntry>> GetPendingAsync(Guid employeeId) =>
        await js.InvokeAsync<PendingTimeEntry[]>("offlineTime.getPending", employeeId.ToString("D"));

    public Task SavePendingAsync(PendingTimeEntry entry) =>
        js.InvokeVoidAsync("offlineTime.savePending", entry).AsTask();

    public Task DeletePendingAsync(Guid id) =>
        js.InvokeVoidAsync("offlineTime.deletePending", id.ToString("D")).AsTask();
}
