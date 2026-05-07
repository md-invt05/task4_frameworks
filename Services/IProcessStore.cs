using task4_frameworks.Models;

namespace task4_frameworks.Services;

public interface IProcessStore
{
    BookingProcess GetOrCreate(string processKey);

    BookingProcess? TryGet(string processKey);

    object GetLock(string processKey);
}
