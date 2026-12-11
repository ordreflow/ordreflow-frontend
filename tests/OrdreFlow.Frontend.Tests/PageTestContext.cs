using System.Net;
using System.Net.Http.Json;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using OrdreFlow.Frontend.Models;
using OrdreFlow.Frontend.Services;

namespace OrdreFlow.Frontend.Tests;

public abstract class PageTestContext : TestContext
{
    protected readonly EmployeeResponse Manager = new(
        Guid.NewGuid(), "Manager", "manager@example.com", null, "Active", DateTime.UtcNow,
        ["DepartmentManager", "CatagoryReviewer", "Payroll"]);

    protected readonly TestApi Api = new();

    protected PageTestContext()
    {
        JSInterop.SetupVoid("localStorage.setItem", _ => true).SetVoidResult();
        JSInterop.SetupVoid("localStorage.removeItem", _ => true).SetVoidResult();
        JSInterop.Setup<bool>("offlineTime.isOnline", _ => true).SetResult(true);
        Services.AddSingleton(new HttpClient(Api) { BaseAddress = new Uri("https://localhost/") });
        Services.AddScoped<AuthState>();
        Services.AddScoped<EmployeesApiClient>();
        Services.AddScoped<WorkItemsApiClient>();
        Services.AddSingleton<MemoryOfflineStore>();
        Services.AddSingleton<IOfflineStore>(sp => sp.GetRequiredService<MemoryOfflineStore>());
        Services.AddScoped<OfflineWorkCatalog>();
        Services.AddScoped<OfflineTimeEntries>();
        Services.AddScoped<WorkPlanningApiClient>();
        Services.AddScoped<DepartmentsApiClient>();
        Services.AddScoped<ExportsApiClient>();
        Services.AddScoped<RegistrationPeriodApiClient>();
        Api.Json("api/employees/me", Manager);
        // No company period by default; tests that need one replace this response.
        Api.Json("api/registration-period", new RegistrationPeriodResponse(
            false, null, null, DateOnly.FromDateTime(DateTime.Today), null, null, "UTC", null));
    }

    protected sealed class TestApi : HttpMessageHandler
    {
        private readonly Dictionary<(HttpMethod, string), Func<HttpResponseMessage>> responses = new();
        public List<(HttpMethod Method, string Path, string? Body, string? IdempotencyKey)> Requests { get; } = [];

        // Full path with query string, for endpoints whose parameters are in the query.
        public List<string> RequestUris { get; } = [];

        public void Json<T>(string path, T value) =>
            responses[(HttpMethod.Get, path)] = () => new(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(value)
            };

        public void PostJson<T>(string path, T value) =>
            responses[(HttpMethod.Post, path)] = () => new(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(value)
            };

        public void PutJson<T>(string path, T value) =>
            responses[(HttpMethod.Put, path)] = () => new(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(value)
            };

        public void File(string path, byte[] content, string contentType, string fileName) =>
            responses[(HttpMethod.Get, path)] = () =>
            {
                var file = new ByteArrayContent(content);
                file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
                file.Headers.ContentDisposition = new System.Net.Http.Headers.ContentDispositionHeaderValue("attachment")
                {
                    FileName = fileName
                };
                return new(HttpStatusCode.OK) { Content = file };
            };

        public void Accept(HttpMethod method, string path, HttpStatusCode status = HttpStatusCode.NoContent) =>
            responses[(method, path)] = () => new(status);

        public void Fail(HttpMethod method, string path, HttpStatusCode status, ApiError error) =>
            responses[(method, path)] = () => new(status)
            {
                Content = JsonContent.Create(new[] { error })
            };

        public void Offline(HttpMethod method, string path) =>
            responses[(method, path)] = () => throw new HttpRequestException("Disconnected");

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath.TrimStart('/');
            var body = request.Content is null
                ? null
                : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add((request.Method, path, body,
                request.Headers.TryGetValues("Idempotency-Key", out var keys) ? keys.Single() : null));
            RequestUris.Add(request.RequestUri.PathAndQuery);
            if (!responses.TryGetValue((request.Method, path), out var respond))
                throw new InvalidOperationException($"Unexpected API request: {request.Method} {path}");
            return respond();
        }
    }
}
