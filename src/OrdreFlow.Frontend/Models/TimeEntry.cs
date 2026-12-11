using System.Text.Json.Serialization;

namespace OrdreFlow.Frontend.Models;

public static class TimeEntryStatuses
{
    public const string Draft = "Draft";
    public const string ReadyForApproval = "ReadyForApproval";
}

public sealed record CreateTimeEntryRequest(
    Guid TaskId,
    DateTime Date,
    decimal Hours,
    string? Comment,
    string Status = TimeEntryStatuses.ReadyForApproval);

public sealed record ExportTimeEntriesRequest(
    DateOnly FromDate,
    DateOnly ToDate);

public sealed record DownloadedFile(
    byte[] Content,
    string FileName,
    string ContentType);

public sealed record TimeEntryResponse(
    Guid Id,
    Guid TaskId,
    DateTime Date,
    decimal Hours,
    string? Comment,
    Guid EmployeeId,
    string Status,
    string? RejectionReason = null,
    string? EmployeeName = null,
    string? TaskName = null,
    string? CategoryName = null,
    string? DepartmentName = null);

public sealed record UpdateTimeEntryRequest(
    DateTime Date,
    decimal Hours,
    string? Comment,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Status = null);

public sealed record ViewTimeEntriesRequest(
    DateOnly FromDate,
    DateOnly ToDate);

public sealed record ViewTimeEntriesResponse(
    IReadOnlyCollection<TimeEntryResponse> Items);

public sealed record TimeEntryAuditResponse(
    Guid Id,
    Guid TimeEntryId,
    Guid ActorId,
    DateTime AuditTime,
    string Status,
    Guid TaskId,
    DateOnly WorkDate,
    decimal Duration,
    string Description,
    Guid? ClosedBy);

public sealed record GetTimeEntryAuditsResponse(IReadOnlyCollection<TimeEntryAuditResponse> Items);

public sealed record WeeklyTotalResponse(
    DateOnly FromDate,
    DateOnly ToDate,
    decimal TotalHours);
