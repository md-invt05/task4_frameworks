namespace task4_frameworks.Models;

public sealed class BookingProcess
{
    private readonly HashSet<string> _processedIdempotencyKeys = new(StringComparer.Ordinal);

    public BookingProcess(string processKey)
    {
        ProcessKey = processKey;
    }

    public string ProcessKey { get; }

    public BookingState State { get; private set; } = BookingState.New;

    public DateTimeOffset LastChangedAt { get; private set; } = DateTimeOffset.UtcNow;

    public IReadOnlyCollection<string> ProcessedIdempotencyKeys => _processedIdempotencyKeys;

    public bool HasProcessed(string idempotencyKey) => _processedIdempotencyKeys.Contains(idempotencyKey);

    public void MarkProcessed(string idempotencyKey) => _processedIdempotencyKeys.Add(idempotencyKey);

    public void ChangeState(BookingState state)
    {
        State = state;
        LastChangedAt = DateTimeOffset.UtcNow;
    }
}
