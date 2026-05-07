using task4_frameworks.Models;

namespace task4_frameworks.Services;

public sealed class BookingStateMachineService
{
    private readonly IProcessStore _store;
    private readonly AppMetricsService _metrics;
    private readonly ILogger<BookingStateMachineService> _logger;

    public BookingStateMachineService(
        IProcessStore store,
        AppMetricsService metrics,
        ILogger<BookingStateMachineService> logger)
    {
        _store = store;
        _metrics = metrics;
        _logger = logger;
    }

    public EventProcessingResponse ProcessEvent(string processKey, BookingEventRequest request)
    {
        using var latency = _metrics.MeasureStepLatency();

        var processLock = _store.GetLock(processKey);
        lock (processLock)
        {
            var process = _store.GetOrCreate(processKey);

            if (process.HasProcessed(request.IdempotencyKey))
            {
                _metrics.IncrementDuplicateDeliveries();
                _logger.LogInformation(
                    "Duplicate event ignored. ProcessKey={ProcessKey}, EventType={EventType}, IdempotencyKey={IdempotencyKey}, State={State}, CorrelationId={CorrelationId}",
                    processKey,
                    request.EventType,
                    request.IdempotencyKey,
                    process.State,
                    request.CorrelationId);

                return new EventProcessingResponse(
                    process.ProcessKey,
                    process.State,
                    IsDuplicate: true,
                    IsCompensated: false,
                    IsError: false,
                    Message: "Duplicate event was ignored",
                    request.CorrelationId);
            }

            var previousState = process.State;

            if (ShouldCompensate(process.State, request))
            {
                process.ChangeState(BookingState.Compensated);
                process.MarkProcessed(request.IdempotencyKey);
                _metrics.IncrementFailedTransitions();
                _metrics.IncrementCompensations();

                _logger.LogError(
                    "Event failed and compensation was executed. ProcessKey={ProcessKey}, EventType={EventType}, PreviousState={PreviousState}, NewState={NewState}, CorrelationId={CorrelationId}",
                    processKey,
                    request.EventType,
                    previousState,
                    process.State,
                    request.CorrelationId);

                _logger.LogWarning(
                    "Compensation completed. Room reservation was rolled back. ProcessKey={ProcessKey}, CorrelationId={CorrelationId}",
                    processKey,
                    request.CorrelationId);

                return new EventProcessingResponse(
                    process.ProcessKey,
                    process.State,
                    IsDuplicate: false,
                    IsCompensated: true,
                    IsError: true,
                    Message: "NotifyParticipant failed. Previous room reservation was compensated",
                    request.CorrelationId);
            }

            if (!TryGetNextState(process.State, request.EventType, out var nextState))
            {
                process.MarkProcessed(request.IdempotencyKey);
                _metrics.IncrementFailedTransitions();

                _logger.LogError(
                    "Invalid transition. ProcessKey={ProcessKey}, EventType={EventType}, State={State}, CorrelationId={CorrelationId}",
                    processKey,
                    request.EventType,
                    process.State,
                    request.CorrelationId);

                return new EventProcessingResponse(
                    process.ProcessKey,
                    process.State,
                    IsDuplicate: false,
                    IsCompensated: false,
                    IsError: true,
                    Message: $"Event {request.EventType} cannot be applied to state {process.State}",
                    request.CorrelationId);
            }

            process.ChangeState(nextState);
            process.MarkProcessed(request.IdempotencyKey);
            _metrics.IncrementSuccessfulTransitions();

            _logger.LogInformation(
                "State transition completed. ProcessKey={ProcessKey}, EventType={EventType}, PreviousState={PreviousState}, NewState={NewState}, CorrelationId={CorrelationId}",
                processKey,
                request.EventType,
                previousState,
                process.State,
                request.CorrelationId);

            return new EventProcessingResponse(
                process.ProcessKey,
                process.State,
                IsDuplicate: false,
                IsCompensated: false,
                IsError: false,
                Message: "Event was processed successfully",
                request.CorrelationId);
        }
    }

    private static bool ShouldCompensate(BookingState state, BookingEventRequest request) =>
        state == BookingState.RoomReserved &&
        request.EventType == BookingEventType.NotifyParticipant &&
        request.SimulateFailure;

    private static bool TryGetNextState(
        BookingState currentState,
        BookingEventType eventType,
        out BookingState nextState)
    {
        if (eventType == BookingEventType.Cancel &&
            currentState is BookingState.New or BookingState.RoomReserved or BookingState.ParticipantNotified)
        {
            nextState = BookingState.Cancelled;
            return true;
        }

        nextState = (currentState, eventType) switch
        {
            (BookingState.New, BookingEventType.ReserveRoom) => BookingState.RoomReserved,
            (BookingState.RoomReserved, BookingEventType.NotifyParticipant) => BookingState.ParticipantNotified,
            (BookingState.ParticipantNotified, BookingEventType.Confirm) => BookingState.Confirmed,
            _ => currentState
        };

        return nextState != currentState;
    }
}
