namespace task4_frameworks.Services;

public sealed class DegradationService
{
    private int _isCritical;

    public bool IsCritical => Volatile.Read(ref _isCritical) == 1;

    public void MarkCritical() => Volatile.Write(ref _isCritical, 1);

    public void ClearCritical() => Volatile.Write(ref _isCritical, 0);
}
