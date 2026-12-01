using Microsoft.JSInterop;
using OrdreFlow.Frontend.Models;

namespace OrdreFlow.Frontend.Services;

public sealed class OfflineTimeEntries(ITimeEntriesApiClient api, IOfflineStore store, AuthState auth, IJSRuntime js) : IAsyncDisposable
{
    private readonly SemaphoreSlim syncLock = new(1, 1);
    private readonly CancellationTokenSource stopping = new();
    private DotNetObjectReference<OfflineTimeEntries>? callback;
    private Task? polling;

    public event Action? Changed;

    public async Task StartAsync()
    {
        if (polling is not null)
        {
            _ = SyncAsync();
            return;
        }
        callback = DotNetObjectReference.Create(this);
        await js.InvokeVoidAsync("offlineTime.watchOnline", callback);
        polling = PollAsync(stopping.Token);
        _ = SyncAsync();
    }

    [JSInvokable]
    public Task OnlineAsync() => SyncAsync();

    public async Task<bool> IsOfflineAsync()
    {
        try { return !await js.InvokeAsync<bool>("offlineTime.isOnline"); }
        catch (JSException) { return false; }
    }

    public async Task<IReadOnlyList<PendingTimeEntry>> GetPendingAsync()
    {
        if (!auth.IsAuthenticated || auth.User is null) return [];
        return await store.GetPendingAsync(auth.User.Id);
    }

    // A write that times out may have reached the server. Keep the same ID on every retry.
    public async Task QueueAsync(CreateTimeEntryRequest request, Guid clientRequestId)
    {
        if (!auth.IsAuthenticated || auth.User is null)
            throw new InvalidOperationException("Sign in before saving time offline.");
        await store.SavePendingAsync(new PendingTimeEntry(clientRequestId, auth.User.Id, request, DateTime.UtcNow));
        Changed?.Invoke();
    }

    public async Task DiscardAsync(Guid id)
    {
        if (!(await GetPendingAsync()).Any(entry => entry.Id == id)) return;
        await store.DeletePendingAsync(id);
        Changed?.Invoke();
    }

    public async Task RetryAsync(Guid id)
    {
        var entry = (await GetPendingAsync()).FirstOrDefault(item => item.Id == id);
        if (entry is null) return;
        await store.SavePendingAsync(entry with { SyncError = null });
        Changed?.Invoke();
        await SyncAsync();
    }

    public async Task SyncAsync()
    {
        if (!auth.IsAuthenticated || auth.User is null || await IsOfflineAsync() || !await syncLock.WaitAsync(0)) return;
        try
        {
            var employeeId = auth.User.Id;
            foreach (var entry in await store.GetPendingAsync(employeeId))
            {
                if (!auth.IsAuthenticated || auth.User?.Id != employeeId) break;
                if (entry.SyncError is not null) continue;

                var result = await api.CreateAsync(entry.Request, entry.Id);
                if (result.IsSuccess)
                {
                    await store.DeletePendingAsync(entry.Id);
                    Changed?.Invoke();
                }
                else if (result.Errors.Any(error => error.Code is "network_error" or "timeout" or "server_unavailable"))
                    break;
                else if (auth.IsAuthenticated && auth.User?.Id == employeeId)
                {
                    await store.SavePendingAsync(entry with
                    {
                        SyncError = string.Join(" ", result.Errors.Select(error => error.Message))
                    });
                    Changed?.Invoke();
                }
            }
        }
        catch (JSException)
        {
            // A disabled or full browser store cannot be synchronized; leave its entries untouched.
        }
        finally { syncLock.Release(); }
    }

    private async Task PollAsync(CancellationToken token)
    {
        try
        {
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));
            while (await timer.WaitForNextTickAsync(token)) await SyncAsync();
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }

    public async ValueTask DisposeAsync()
    {
        stopping.Cancel();
        if (polling is not null) await polling;
        if (callback is not null)
        {
            try { await js.InvokeVoidAsync("offlineTime.unwatchOnline"); }
            catch (JSException) { }
            callback.Dispose();
        }
        stopping.Dispose();
        syncLock.Dispose();
    }
}
