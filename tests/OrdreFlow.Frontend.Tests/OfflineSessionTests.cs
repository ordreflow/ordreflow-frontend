using System.Text.Json;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using OrdreFlow.Frontend.Layout;
using OrdreFlow.Frontend.Models;
using OrdreFlow.Frontend.Services;
using Xunit;

namespace OrdreFlow.Frontend.Tests;

public sealed class OfflineSessionTests : PageTestContext
{
    [Fact]
    public void StoredProfileAllowsAppToOpenWhenProfileEndpointIsOffline()
    {
        var savedUser = Manager;
        var session = JsonSerializer.Serialize(new
        {
            AccessToken = "token",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            User = savedUser
        });
        JSInterop.Setup<string?>("localStorage.getItem", _ => true).SetResult(session);
        JSInterop.SetupVoid("offlineTime.watchOnline", _ => true).SetVoidResult();
        Services.AddScoped<ITimeEntriesApiClient, TimeEntriesApiClient>();
        Services.AddScoped<BackendHealthClient>();
        Api.Offline(HttpMethod.Get, "api/employees/me");
        Api.Offline(HttpMethod.Get, "api/health");

        var layout = RenderComponent<MainLayout>(parameters => parameters.Add(
            component => component.Body, builder => builder.AddContent(0, "Offline overview")));

        layout.WaitForAssertion(() =>
        {
            Assert.Contains("Offline overview", layout.Find("main").TextContent);
            Assert.Equal(savedUser.Id, Services.GetRequiredService<AuthState>().User?.Id);
        });
    }
}
