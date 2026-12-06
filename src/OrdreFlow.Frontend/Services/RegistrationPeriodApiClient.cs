using System.Net.Http.Json;
using OrdreFlow.Frontend.Models;

namespace OrdreFlow.Frontend.Services;

public sealed class RegistrationPeriodApiClient(HttpClient httpClient)
{
    public Task<ApiResult<RegistrationPeriodResponse>> GetAsync(CancellationToken cancellationToken = default) =>
        ApiResponse.ReadAsync<RegistrationPeriodResponse>(
            () => httpClient.GetAsync("api/registration-period", cancellationToken), cancellationToken);

    public Task<ApiResult<RegistrationPeriodResponse>> SetAsync(
        SetRegistrationPeriodRequest request,
        CancellationToken cancellationToken = default) =>
        ApiResponse.ReadAsync<RegistrationPeriodResponse>(
            () => httpClient.PutAsJsonAsync("api/registration-period", request, cancellationToken), cancellationToken);
}
