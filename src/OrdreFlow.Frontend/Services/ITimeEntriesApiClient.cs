using OrdreFlow.Frontend.Models;

namespace OrdreFlow.Frontend.Services;

public interface ITimeEntriesApiClient
{
    Task<ApiResult<ViewTimeEntriesResponse>> GetEntriesAsync(
        DateOnly fromDate,
        DateOnly toDate,
        CancellationToken cancellationToken = default);

    Task<ApiResult<ViewTimeEntriesResponse>> GetReviewerEntriesAsync(
        DateOnly fromDate,
        DateOnly toDate,
        CancellationToken cancellationToken = default);

    Task<ApiResult<TimeEntryResponse>> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<ApiResult<bool>> AcceptAsync(Guid id, CancellationToken cancellationToken = default);

    Task<ApiResult<bool>> ReturnAsync(Guid id, RejectTimeEntryRequest request, CancellationToken cancellationToken = default);

    Task<ApiResult<ViewTimeEntryReviewsResponse>> GetReviewsAsync(
        Guid timeEntryId,
        CancellationToken cancellationToken = default);

    Task<ApiResult<GetTimeEntryAuditsResponse>> GetAuditsAsync(
        Guid timeEntryId,
        CancellationToken cancellationToken = default);

    Task<ApiResult<bool>> CreateAsync(
        CreateTimeEntryRequest request,
        Guid? clientRequestId = null,
        CancellationToken cancellationToken = default);

    Task<ApiResult<bool>> UpdateAsync(
        Guid id,
        UpdateTimeEntryRequest request,
        CancellationToken cancellationToken = default);

    Task<ApiResult<bool>> DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
