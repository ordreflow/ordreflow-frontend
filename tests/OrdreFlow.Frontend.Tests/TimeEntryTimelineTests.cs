using System.Net;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using OrdreFlow.Frontend.Models;
using OrdreFlow.Frontend.Pages;
using OrdreFlow.Frontend.Services;
using Xunit;

namespace OrdreFlow.Frontend.Tests;

public sealed class TimeEntryTimelineTests : PageTestContext
{
    private readonly Guid entryId = Guid.NewGuid();
    private readonly Guid taskId = Guid.NewGuid();

    public TimeEntryTimelineTests()
    {
        Services.AddScoped<ITimeEntriesApiClient, TimeEntriesApiClient>();
        Api.Json("api/work-items", new ItemsResponse<AccessibleWorkResponse>([
            new(taskId, "Montage", null, "Work", false, true, null, null,
                Guid.NewGuid(), "Produktion", Guid.NewGuid(), "Værksted")
        ]));
        Api.Json("api/time_entries", new ViewTimeEntriesResponse([
            new(entryId, taskId, DateTime.Today, 2m, null, Manager.Id, "Approved")
        ]));
        var auth = Services.GetRequiredService<AuthState>();
        auth.SignInAsync(new LoginResponse("token", "Bearer", DateTime.UtcNow.AddHours(1))).GetAwaiter().GetResult();
        auth.SetUserAsync(Manager).GetAwaiter().GetResult();
    }

    [Fact]
    public void TimelineLoadsOnDemandAndShowsAuditVersionsInApiOrder()
    {
        var actor = Guid.NewGuid();
        var path = $"api/time_entries/{entryId:D}/audits";
        Api.Json(path, new GetTimeEntryAuditsResponse([
            new(Guid.NewGuid(), entryId, Manager.Id, DateTime.UtcNow.AddHours(-1), "ReadyForApproval", taskId,
                DateOnly.FromDateTime(DateTime.Today), 1.5m, "Første version", null),
            new(Guid.NewGuid(), entryId, actor, DateTime.UtcNow, "Approved", taskId,
                DateOnly.FromDateTime(DateTime.Today), 2m, "Anden version", null)
        ]));
        var page = RenderComponent<TimeEntries>();
        page.WaitForAssertion(() => Assert.Contains("Vis tidslinje", page.Markup));
        Assert.DoesNotContain(Api.Requests, request => request.Path == path);

        page.FindAll("button").Single(button => button.TextContent.Contains("Vis tidslinje")).Click();
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll(".timeline-item").Count));
        var items = page.FindAll(".timeline-item");
        Assert.Contains("Første version", items[0].TextContent);
        Assert.Contains("1,5 timer", items[0].TextContent);
        Assert.Contains("Montage", items[0].TextContent);
        Assert.Contains("Anden version", items[1].TextContent);
        Assert.Contains("Godkendt", items[1].TextContent);
        Assert.DoesNotContain(actor.ToString(), items[1].TextContent);
        page.FindAll("button").Single(button => button.TextContent.Contains("Skjul tidslinje")).Click();
        page.FindAll("button").Single(button => button.TextContent.Contains("Vis tidslinje")).Click();
        Assert.Single(Api.Requests, request => request.Path == path);
    }

    [Fact]
    public void TimelineErrorCanBeRetriedAndEmptyHistoryIsShown()
    {
        var path = $"api/time_entries/{entryId:D}/audits";
        Api.Fail(HttpMethod.Get, path, HttpStatusCode.Forbidden, new ApiError("forbidden", "Ingen adgang."));
        var page = RenderComponent<TimeEntries>();
        page.WaitForAssertion(() => Assert.Contains("Vis tidslinje", page.Markup));
        page.FindAll("button").Single(button => button.TextContent.Contains("Vis tidslinje")).Click();
        page.WaitForAssertion(() => Assert.Contains("Ingen adgang.", page.Markup));

        Api.Json(path, new GetTimeEntryAuditsResponse([]));
        page.FindAll("button").Single(button => button.TextContent.Contains("Prøv igen")).Click();
        page.WaitForAssertion(() => Assert.Contains("Ingen historik for denne registrering.", page.Markup));
        Assert.Equal(2, Api.Requests.Count(request => request.Path == path));
    }
}
