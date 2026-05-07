using System.Collections.Concurrent;
using task4_frameworks.Models;

namespace task4_frameworks.Services;

public sealed class InMemoryProcessStore : IProcessStore
{
    private readonly ConcurrentDictionary<string, BookingProcess> _processes = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, object> _locks = new(StringComparer.Ordinal);

    public BookingProcess GetOrCreate(string processKey) =>
        _processes.GetOrAdd(processKey, key => new BookingProcess(key));

    public BookingProcess? TryGet(string processKey) =>
        _processes.TryGetValue(processKey, out var process) ? process : null;

    public object GetLock(string processKey) =>
        _locks.GetOrAdd(processKey, _ => new object());
}
