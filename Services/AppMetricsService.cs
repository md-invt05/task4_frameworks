using System.Diagnostics;

namespace task4_frameworks.Services;

public sealed class AppMetricsService
{
    private long _successfulTransitions;
    private long _failedTransitions;
    private long _duplicateDeliveries;
    private long _compensations;
    private long _stepLatencyMeasurements;
    private long _totalStepLatencyMilliseconds;

    public IDisposable MeasureStepLatency()
    {
        var stopwatch = Stopwatch.StartNew();
        return new StepLatencyMeasurement(this, stopwatch);
    }

    public void IncrementSuccessfulTransitions() => Interlocked.Increment(ref _successfulTransitions);

    public void IncrementFailedTransitions() => Interlocked.Increment(ref _failedTransitions);

    public void IncrementDuplicateDeliveries() => Interlocked.Increment(ref _duplicateDeliveries);

    public void IncrementCompensations() => Interlocked.Increment(ref _compensations);

    public MetricsSnapshot GetSnapshot()
    {
        var measurements = Interlocked.Read(ref _stepLatencyMeasurements);
        var totalLatency = Interlocked.Read(ref _totalStepLatencyMilliseconds);

        return new MetricsSnapshot(
            SuccessfulTransitions: Interlocked.Read(ref _successfulTransitions),
            FailedTransitions: Interlocked.Read(ref _failedTransitions),
            DuplicateDeliveries: Interlocked.Read(ref _duplicateDeliveries),
            Compensations: Interlocked.Read(ref _compensations),
            StepLatencyMeasurements: measurements,
            AverageStepLatencyMilliseconds: measurements == 0 ? 0 : Math.Round((double)totalLatency / measurements, 2));
    }

    private void RecordStepLatency(long elapsedMilliseconds)
    {
        Interlocked.Increment(ref _stepLatencyMeasurements);
        Interlocked.Add(ref _totalStepLatencyMilliseconds, elapsedMilliseconds);
    }

    private sealed class StepLatencyMeasurement : IDisposable
    {
        private readonly AppMetricsService _metrics;
        private readonly Stopwatch _stopwatch;
        private bool _disposed;

        public StepLatencyMeasurement(AppMetricsService metrics, Stopwatch stopwatch)
        {
            _metrics = metrics;
            _stopwatch = stopwatch;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _stopwatch.Stop();
            _metrics.RecordStepLatency(_stopwatch.ElapsedMilliseconds);
            _disposed = true;
        }
    }
}

public sealed record MetricsSnapshot(
    long SuccessfulTransitions,
    long FailedTransitions,
    long DuplicateDeliveries,
    long Compensations,
    long StepLatencyMeasurements,
    double AverageStepLatencyMilliseconds);
