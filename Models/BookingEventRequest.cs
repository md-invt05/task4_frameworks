namespace task4_frameworks.Models;

public sealed record BookingEventRequest(
    BookingEventType EventType,
    string IdempotencyKey,
    string CorrelationId,
    bool SimulateFailure = false);
