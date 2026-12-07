using System.Net;
using System.Text.Json;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using OrdreFlow.Frontend.Models;
using OrdreFlow.Frontend.Pages;
using OrdreFlow.Frontend.Services;
using Xunit;

namespace OrdreFlow.Frontend.Tests;

public sealed class OfflineTimeTests : PageTestContext
{
    private readonly AccessibleWorkResponse work;

    public OfflineTimeTests()
    {
        Services.AddScoped<ITimeEntriesApiClient, TimeEntriesApiClient>();
        Services.AddScoped<TimeEntrySaveNotice>();
        work = new AccessibleWorkResponse(Guid.NewGuid(), "Montage", null, "Work", false, true,
            null, null, Guid.NewGuid(), "Produktion", Guid.NewGuid(), "Værksted");
        Api.Json("api/work-items", new ItemsResponse<AccessibleWorkResponse>([work]));
        Api.Json("api/time_entries", new ViewTimeEntriesResponse([]));
        SignInAsync(Manager).GetAwaiter().GetResult();
    }

    [Fact]
    public async Task CachedTasksAllowOfflineRegistrationAndReconnectSyncsOnce()
    {
        var online = RenderComponent<Tasks>();
        online.WaitForAssertion(() => Assert.Contains("Montage", online.Markup));
        Api.Offline(HttpMethod.Get, "api/work-items");
        var cachedTasks = RenderComponent<Tasks>();
        cachedTasks.WaitForAssertion(() =>
        {
            Assert.Contains("Viser gemte arbejdsopgaver", cachedTasks.Markup);
            Assert.Contains("Montage", cachedTasks.Find(".task-list").TextContent);
        });
        Api.Offline(HttpMethod.Post, "api/time_entries");
        Api.Offline(HttpMethod.Get, "api/time_entries");

        // A new component instance reads the persisted catalog, as it would after reopening the app.
        var form = RenderComponent<RegisterTime>();
        form.WaitForAssertion(() => Assert.Contains("Viser gemte arbejdsopgaver", form.Markup));
        form.Find("form").Submit();
        var navigation = Services.GetRequiredService<NavigationManager>();
        form.WaitForAssertion(() => Assert.EndsWith($"/?date={DateTime.Today:yyyy-MM-dd}", navigation.Uri));

        var pending = Services.GetRequiredService<OfflineTimeEntries>();
        var queued = await pending.GetPendingAsync();
        Assert.Single(queued);
        Assert.Equal(work.Id, queued[0].Request.TaskId);
        var home = RenderComponent<Home>();
        home.WaitForAssertion(() =>
        {
            Assert.Contains("venter på synkronisering", home.Markup);
            Assert.Contains("Montage", home.Markup);
        });

        Api.Accept(HttpMethod.Post, "api/time_entries", HttpStatusCode.Created);
        Api.Json("api/time_entries", new ViewTimeEntriesResponse([
            new TimeEntryResponse(Guid.NewGuid(), work.Id, DateTime.Today, 1m, null, Manager.Id, "Draft")
        ]));
        await pending.SyncAsync();
        home.WaitForAssertion(() =>
        {
            Assert.Empty(home.FindAll("section[aria-label='Registreringer, der venter på synkronisering']"));
            Assert.Contains("1 t", home.Markup);
        });
        Assert.Empty(await pending.GetPendingAsync());
        var posts = Api.Requests.Where(request => request.Method == HttpMethod.Post && request.Path == "api/time_entries").ToArray();
        Assert.Equal(2, posts.Length);
        Assert.Equal(posts[0].IdempotencyKey, posts[1].IdempotencyKey);
        await pending.SyncAsync();
        Assert.Equal(2, Api.Requests.Count(request => request.Method == HttpMethod.Post && request.Path == "api/time_entries"));
    }

    [Fact]
    public async Task BrowserOfflineStateSkipsNetworkRequests()
    {
        var online = RenderComponent<Tasks>();
        online.WaitForAssertion(() => Assert.Contains("Montage", online.Markup));
        var requestsBefore = Api.Requests.Count;
        JSInterop.Setup<bool>("offlineTime.isOnline", _ => true).SetResult(false);

        var form = RenderComponent<RegisterTime>();
        form.WaitForAssertion(() => Assert.Contains("Viser gemte arbejdsopgaver", form.Markup));
        form.Find("form").Submit();
        form.WaitForAssertion(() => Assert.EndsWith($"/?date={DateTime.Today:yyyy-MM-dd}",
            Services.GetRequiredService<NavigationManager>().Uri));
        Assert.Equal(requestsBefore, Api.Requests.Count);
        Assert.Single(await Services.GetRequiredService<OfflineTimeEntries>().GetPendingAsync());
    }

    [Fact]
    public async Task OfflineDraftKeepsStatusWhenSynced()
    {
        RenderComponent<Tasks>().WaitForAssertion(() => Assert.NotEmpty(Api.Requests));
        JSInterop.Setup<bool>("offlineTime.isOnline", _ => true).SetResult(false);
        var form = RenderComponent<RegisterTime>();
        var buttons = form.WaitForElements("button[type=submit]", 2);
        buttons[1].Click();
        if ((await Services.GetRequiredService<OfflineTimeEntries>().GetPendingAsync()).Count == 0)
            form.Find("form").Submit();
        var offline = Services.GetRequiredService<OfflineTimeEntries>();
        form.WaitForAssertion(() => Assert.EndsWith($"/?date={DateTime.Today:yyyy-MM-dd}",
            Services.GetRequiredService<NavigationManager>().Uri));
        Assert.Equal("Draft", Assert.Single(await offline.GetPendingAsync()).Request.Status);

        JSInterop.Setup<bool>("offlineTime.isOnline", _ => true).SetResult(true);
        Api.Accept(HttpMethod.Post, "api/time_entries", HttpStatusCode.Created);
        await offline.SyncAsync();
        Assert.Empty(await offline.GetPendingAsync());
        var request = Assert.Single(Api.Requests, request => request.Method == HttpMethod.Post);
        using var json = JsonDocument.Parse(request.Body!);
        Assert.Equal("Draft", json.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public void PreviouslyQueuedRequestsDefaultToReadyForApproval()
    {
        var json = $"{{\"taskId\":\"{work.Id}\",\"date\":\"2026-01-01\",\"hours\":1,\"comment\":null}}";
        var request = JsonSerializer.Deserialize<CreateTimeEntryRequest>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.Equal("ReadyForApproval", request!.Status);
    }

    [Fact]
    public async Task QueueSurvivesSignOutButIsOnlyVisibleToItsOwner()
    {
        var offline = Services.GetRequiredService<OfflineTimeEntries>();
        await offline.QueueAsync(new CreateTimeEntryRequest(work.Id, DateTime.Today, 2m, null), Guid.NewGuid());
        var auth = Services.GetRequiredService<AuthState>();
        await auth.SignOutAsync();
        Assert.Empty(await offline.GetPendingAsync());

        var colleague = Manager with { Id = Guid.NewGuid(), Name = "Colleague" };
        await SignInAsync(colleague);
        Assert.Empty(await offline.GetPendingAsync());
        await SignInAsync(Manager);
        Assert.Single(await offline.GetPendingAsync());
    }

    [Fact]
    public async Task ServerRejectionKeepsPendingRegistrationForAttention()
    {
        var offline = Services.GetRequiredService<OfflineTimeEntries>();
        await offline.QueueAsync(new CreateTimeEntryRequest(work.Id, DateTime.Today, 2m, null), Guid.NewGuid());
        Api.Fail(HttpMethod.Post, "api/time_entries", HttpStatusCode.BadRequest,
            new ApiError("InvalidEntry", "Opgaven er ikke længere tilgængelig."));

        await offline.SyncAsync();
        var home = RenderComponent<Home>();
        home.WaitForAssertion(() => Assert.Contains("Opgaven er ikke længere tilgængelig.", home.Markup));
        await offline.SyncAsync();
        Assert.Single(Api.Requests, request => request.Method == HttpMethod.Post);
    }

    [Fact]
    public async Task TemporaryServerFailureIsRetriedWithoutDiscardingTheEntry()
    {
        var offline = Services.GetRequiredService<OfflineTimeEntries>();
        await offline.QueueAsync(new CreateTimeEntryRequest(work.Id, DateTime.Today, 2m, null), Guid.NewGuid());
        Api.Fail(HttpMethod.Post, "api/time_entries", HttpStatusCode.ServiceUnavailable,
            new ApiError("Busy", "Server busy"));

        await offline.SyncAsync();
        var pending = Assert.Single(await offline.GetPendingAsync());
        Assert.Null(pending.SyncError);

        Api.Accept(HttpMethod.Post, "api/time_entries", HttpStatusCode.Created);
        await offline.SyncAsync();
        Assert.Empty(await offline.GetPendingAsync());
    }

    [Fact]
    public async Task FailedDeviceWriteDoesNotClaimTheTimeWasSaved()
    {
        var online = RenderComponent<Tasks>();
        online.WaitForAssertion(() => Assert.Contains("Montage", online.Markup));
        Api.Offline(HttpMethod.Post, "api/time_entries");
        Services.GetRequiredService<MemoryOfflineStore>().FailWrites = true;
        var form = RenderComponent<RegisterTime>();
        form.WaitForElement("form").Submit();
        form.WaitForAssertion(() =>
        {
            Assert.Contains("Kunne ikke gemme registreringen på enheden", form.Markup);
            Assert.Null(Services.GetRequiredService<TimeEntrySaveNotice>().Take());
        });
        Assert.Empty(await Services.GetRequiredService<OfflineTimeEntries>().GetPendingAsync());
    }

    private async Task SignInAsync(EmployeeResponse employee)
    {
        var auth = Services.GetRequiredService<AuthState>();
        await auth.SignInAsync(new LoginResponse("token", "Bearer", DateTime.UtcNow.AddHours(1)));
        await auth.SetUserAsync(employee);
    }
}
