using System.Net;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using OrdreFlow.Frontend.Models;
using OrdreFlow.Frontend.Pages;
using OrdreFlow.Frontend.Services;
using Xunit;

namespace OrdreFlow.Frontend.Tests;

// UC-20: administrators choose the company registration period; employees see which dates are open.
public sealed class RegistrationPeriodPageTests : PageTestContext
{
    private static readonly DateOnly Today = new(2026, 12, 6);

    private static RegistrationPeriodResponse Weekly() => new(
        true, "Weekly", null, Today, new DateOnly(2026, 11, 30), new DateOnly(2026, 12, 6), "Europe/Copenhagen",
        new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc));

    private static RegistrationPeriodResponse CustomMonthly(int cutoff) => new(
        true, "CustomMonthly", cutoff, Today, new DateOnly(2026, 11, cutoff + 1), new DateOnly(2026, 12, cutoff),
        "Europe/Copenhagen", new DateTime(2026, 12, 6, 9, 0, 0, DateTimeKind.Utc));

    private async Task SignInAsync(params string[] permissions) =>
        await Services.GetRequiredService<AuthState>().SetUserAsync(Manager with { Permissions = [.. permissions] });

    [Fact]
    public async Task Administrator_sees_the_current_period_and_its_open_dates()
    {
        await SignInAsync("Administrator");
        Api.Json("api/registration-period", Weekly());

        var page = RenderComponent<RegistrationPeriod>();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Ugentligt (mandag–søndag)", page.Find(".current-facts").TextContent);
            Assert.Contains("30. nov. 2026 – 6. dec. 2026", page.Find(".open-range").TextContent);
            Assert.True(page.Find("#interval-Weekly").HasAttribute("checked"));
            // Nothing has changed yet, so there is nothing to save.
            Assert.True(page.Find("button[type=submit]").HasAttribute("disabled"));
        });
    }

    [Fact]
    public async Task Administrator_saves_a_custom_monthly_period_with_a_cutoff_day()
    {
        await SignInAsync("Administrator");
        Api.Json("api/registration-period", Weekly());
        Api.PutJson("api/registration-period", CustomMonthly(20));
        var page = RenderComponent<RegistrationPeriod>();

        page.WaitForElement("#interval-CustomMonthly").Change("CustomMonthly");
        Assert.Equal(28, page.FindAll("#cutoff-day option").Count);
        page.Find("#cutoff-day").Change("20");
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
        {
            var request = Assert.Single(Api.Requests, request => request.Method == HttpMethod.Put);
            Assert.Equal("""{"interval":"CustomMonthly","cutoffDay":20}""", request.Body);
            Assert.Contains("gælder med det samme", page.Find(".alert-success").TextContent);
            Assert.Contains("skæringsdag d. 20.", page.Find(".current-facts").TextContent);
        });
    }

    [Fact]
    public async Task Cutoff_day_is_only_shown_and_sent_for_custom_monthly()
    {
        await SignInAsync("Administrator");
        Api.Json("api/registration-period", CustomMonthly(18));
        Api.PutJson("api/registration-period", Weekly() with { Interval = "Monthly" });
        var page = RenderComponent<RegistrationPeriod>();

        page.WaitForElement("#cutoff-day");
        page.Find("#interval-Monthly").Change("Monthly");
        Assert.Empty(page.FindAll("#cutoff-day"));
        page.Find("form").Submit();

        page.WaitForAssertion(() => Assert.Equal("""{"interval":"Monthly","cutoffDay":null}""",
            Assert.Single(Api.Requests, request => request.Method == HttpMethod.Put).Body));
    }

    [Fact]
    public async Task Missing_period_is_explained_and_can_be_set()
    {
        await SignInAsync("Administrator");
        var page = RenderComponent<RegistrationPeriod>();

        page.WaitForAssertion(() =>
        {
            Assert.Contains("ikke valgt en registreringsperiode", page.Find(".not-configured").TextContent);
            Assert.False(page.Find("button[type=submit]").HasAttribute("disabled"));
        });
    }

    [Fact]
    public async Task Server_errors_are_shown_in_danish()
    {
        await SignInAsync("Administrator");
        Api.Json("api/registration-period", Weekly());
        Api.Fail(HttpMethod.Put, "api/registration-period", HttpStatusCode.BadRequest,
            new ApiError("InvalidDayInMonth", "Day in month must be between 1 and 28."));
        var page = RenderComponent<RegistrationPeriod>();

        page.WaitForElement("#interval-Daily").Change("Daily");
        page.Find("form").Submit();

        page.WaitForAssertion(() =>
            Assert.Equal("Vælg en skæringsdag fra 1 til 28.", page.Find(".period-form .alert-danger").TextContent));
    }

    [Theory]
    [InlineData("DepartmentManager")]
    [InlineData("Payroll")]
    public async Task Others_see_the_period_but_cannot_change_it(string permission)
    {
        await SignInAsync(permission);
        Api.Json("api/registration-period", Weekly());

        var page = RenderComponent<RegistrationPeriod>();

        page.WaitForAssertion(() => Assert.Contains("30. nov. 2026", page.Find(".open-range").TextContent));
        Assert.Empty(page.FindAll("form"));
        Assert.Contains("Kun administratorer", page.Markup);
    }

    [Fact]
    public async Task Load_failure_can_be_retried()
    {
        await SignInAsync("Administrator");
        Api.Fail(HttpMethod.Get, "api/registration-period", HttpStatusCode.InternalServerError,
            new ApiError("Unexpected", "Noget gik galt."));
        var page = RenderComponent<RegistrationPeriod>();

        page.WaitForElement(".alert-danger");
        Assert.Empty(page.FindAll("form"));
        Api.Json("api/registration-period", Weekly());
        page.Find(".alert-danger button").Click();

        page.WaitForAssertion(() => Assert.Contains("Ugentligt", page.Find(".current-facts").TextContent));
    }
}

// UC-20: the registration form shows the open period and limits the date picker to it.
public sealed class RegisterTimeOpenPeriodTests : PageTestContext
{
    public RegisterTimeOpenPeriodTests()
    {
        Services.AddScoped<ITimeEntriesApiClient, TimeEntriesApiClient>();
        Services.AddScoped<TimeEntrySaveNotice>();
        Api.Json("api/work-items", new ItemsResponse<AccessibleWorkResponse>([]));
    }

    [Fact]
    public void Open_period_is_shown_next_to_the_date()
    {
        Api.Json("api/registration-period", new RegistrationPeriodResponse(
            true, "Monthly", null, new DateOnly(2026, 12, 6), new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31),
            "Europe/Copenhagen", DateTime.UtcNow));

        var page = RenderComponent<RegisterTime>();

        page.WaitForAssertion(() =>
        {
            Assert.Equal("Åben periode: 1. dec. 2026 – 31. dec. 2026", page.Find(".period-hint").TextContent);
            Assert.Equal("2026-12-01", page.Find("#date").GetAttribute("min"));
            Assert.Equal("2026-12-31", page.Find("#date").GetAttribute("max"));
        });
    }

    [Fact]
    public void Without_a_period_nothing_is_shown_and_the_date_is_not_limited()
    {
        var page = RenderComponent<RegisterTime>();

        page.WaitForAssertion(() => Assert.NotNull(page.Find("#date")));
        Assert.Empty(page.FindAll(".period-hint"));
        Assert.False(page.Find("#date").HasAttribute("min"));
    }

    [Fact]
    public void Offline_the_period_is_not_requested()
    {
        JSInterop.Setup<bool>("offlineTime.isOnline", _ => true).SetResult(false);

        var page = RenderComponent<RegisterTime>();

        page.WaitForAssertion(() => Assert.DoesNotContain("Henter oplysninger", page.Markup));
        Assert.DoesNotContain(Api.Requests, request => request.Path == "api/registration-period");
    }
}
