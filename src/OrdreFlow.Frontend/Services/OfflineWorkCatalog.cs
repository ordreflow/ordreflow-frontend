using Microsoft.JSInterop;
using OrdreFlow.Frontend.Models;

namespace OrdreFlow.Frontend.Services;

public sealed record CatalogResult(
    IReadOnlyList<AccessibleWorkResponse> Items,
    bool IsCached,
    IReadOnlyList<ApiError> Errors)
{
    public bool IsSuccess => Errors.Count == 0;
}

public sealed class OfflineWorkCatalog(WorkItemsApiClient api, IOfflineStore store, AuthState auth, IJSRuntime js)
{
    public async Task<IReadOnlyList<AccessibleWorkResponse>?> GetCachedAsync()
    {
        if (auth.User is not { } user) return null;
        try { return await store.GetWorkAsync(user.Id); }
        catch (JSException) { return null; }
    }

    public async Task<CatalogResult> GetAsync()
    {
        try
        {
            if (!await js.InvokeAsync<bool>("offlineTime.isOnline"))
            {
                if (await GetCachedAsync() is { } offlineWork)
                    return new(offlineWork, true, []);
                return new([], false, [new ApiError("network_error", "Ingen gemte arbejdsopgaver på denne enhed.")]);
            }
        }
        catch (JSException) { /* Fall back to an API request if connection detection is unavailable. */ }

        var result = await api.GetAccessibleAsync();
        if (result.IsSuccess)
        {
            var items = result.Value!.Items;
            if (auth.User is { } user)
            {
                try { await store.SaveWorkAsync(user.Id, items); }
                catch (JSException) { /* Network reads still work when browser storage is disabled. */ }
            }
            return new(items, false, []);
        }

        if (result.Errors.Any(error => error.Code is "network_error" or "timeout" or "server_unavailable"))
        {
            if (await GetCachedAsync() is { } cached)
                return new(cached, true, []);
        }

        return new([], false, result.Errors);
    }
}
