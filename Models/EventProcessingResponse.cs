namespace task4_frameworks.Models;

public sealed record EventProcessingResponse(
    string ProcessKey,
    BookingState State,
    bool IsDuplicate,
    bool IsCompensated,
    bool IsError,
    string Message,
    string CorrelationId);
