namespace OrdreFlow.Frontend.Models;

public sealed record PendingTimeEntry(
    Guid Id,
    Guid EmployeeId,
    CreateTimeEntryRequest Request,
    DateTime QueuedAt,
    string? SyncError = null);
