using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using task4_frameworks.Models;
using task4_frameworks.Services;

namespace Tests;

public sealed class BookingWorkflowTests
{
    [Fact]
    public void Successful_events_move_process_to_confirmed()
    {
        var stateMachine = CreateStateMachine();

        var reserved = stateMachine.ProcessEvent(
            "room-101",
            new BookingEventRequest(BookingEventType.ReserveRoom, "reserve-1", "corr-1"));

        var notified = stateMachine.ProcessEvent(
            "room-101",
            new BookingEventRequest(BookingEventType.NotifyParticipant, "notify-1", "corr-2"));

        var confirmed = stateMachine.ProcessEvent(
            "room-101",
            new BookingEventRequest(BookingEventType.Confirm, "confirm-1", "corr-3"));

        Assert.Equal(BookingState.RoomReserved, reserved.State);
        Assert.Equal(BookingState.ParticipantNotified, notified.State);
        Assert.Equal(BookingState.Confirmed, confirmed.State);
        Assert.False(confirmed.IsError);
    }

    [Fact]
    public void Repeated_idempotency_key_does_not_change_state_again()
    {
        var stateMachine = CreateStateMachine();

        stateMachine.ProcessEvent(
            "room-102",
            new BookingEventRequest(BookingEventType.ReserveRoom, "same-key", "corr-1"));

        var duplicate = stateMachine.ProcessEvent(
            "room-102",
            new BookingEventRequest(BookingEventType.NotifyParticipant, "same-key", "corr-2"));

        Assert.True(duplicate.IsDuplicate);
        Assert.False(duplicate.IsError);
        Assert.Equal(BookingState.RoomReserved, duplicate.State);
    }

    [Fact]
    public void Failed_notification_compensates_previous_reservation()
    {
        var stateMachine = CreateStateMachine();

        stateMachine.ProcessEvent(
            "room-103",
            new BookingEventRequest(BookingEventType.ReserveRoom, "reserve-1", "corr-1"));

        var compensated = stateMachine.ProcessEvent(
            "room-103",
            new BookingEventRequest(
                BookingEventType.NotifyParticipant,
                "notify-1",
                "corr-2",
                SimulateFailure: true));

        Assert.True(compensated.IsError);
        Assert.True(compensated.IsCompensated);
        Assert.Equal(BookingState.Compensated, compensated.State);
    }

    [Fact]
    public async Task Readiness_becomes_unhealthy_when_critical_degradation_is_active()
    {
        var degradation = new DegradationService();
        var healthCheck = new ReadinessHealthCheck(degradation);

        var healthy = await healthCheck.CheckHealthAsync(new HealthCheckContext());
        degradation.MarkCritical();
        var unhealthy = await healthCheck.CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Healthy, healthy.Status);
        Assert.Equal(HealthStatus.Unhealthy, unhealthy.Status);
    }

    private static BookingStateMachineService CreateStateMachine()
    {
        return new BookingStateMachineService(
            new InMemoryProcessStore(),
            new AppMetricsService(),
            new TestLogger<BookingStateMachineService>());
    }
}

internal sealed class TestLogger<T> : ILogger<T>
{
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull =>
        null;

    public bool IsEnabled(LogLevel logLevel) => false;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
    }
}
