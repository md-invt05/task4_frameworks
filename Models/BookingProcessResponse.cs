namespace task4_frameworks.Models;

public sealed record BookingProcessResponse(
    string ProcessKey,
    BookingState State,
    DateTimeOffset LastChangedAt,
    int ProcessedEventsCount)
{
    public static BookingProcessResponse FromProcess(BookingProcess process) =>
        new(
            process.ProcessKey,
            process.State,
            process.LastChangedAt,
            process.ProcessedIdempotencyKeys.Count);
}
