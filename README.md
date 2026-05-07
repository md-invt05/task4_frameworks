# Практическое задание №4: машина состояний бронирования переговорной

Учебная веб-служба на C# / ASP.NET Core Minimal API. Проект моделирует процесс бронирования переговорной комнаты как in-memory машину состояний.

Проект использует уже существующие файлы:

- `task4_frameworks.sln`
- `task4_frameworks.csproj`
- `Program.cs`

Дополнительная папка `csharp` не создается.

## Что реализовано

- Машина состояний бронирования переговорной комнаты.
- Переходы между состояниями по событиям.
- Хранение текущего состояния в памяти по `processKey`.
- Идемпотентность по `idempotencyKey`.
- Компенсация при аварии шага уведомления участника.
- Логи переходов, повторных событий, ошибок и компенсаций с `correlationId`.
- Health checks:
  - `/health/live`
  - `/health/ready`
- Readiness становится неуспешным при критической деградации.
- Простые in-memory метрики:
  - успешные переходы;
  - ошибочные переходы;
  - повторные доставки;
  - компенсации;
  - средняя задержка обработки шага.

## Структура

```text
task4_frameworks/
  Program.cs
  task4_frameworks.csproj
  task4_frameworks.sln
  Models/
    BookingEventRequest.cs
    BookingEventType.cs
    BookingProcess.cs
    BookingProcessResponse.cs
    BookingState.cs
    EventProcessingResponse.cs
  Services/
    AppMetricsService.cs
    BookingStateMachineService.cs
    DegradationService.cs
    InMemoryProcessStore.cs
    IProcessStore.cs
    ReadinessHealthCheck.cs
  Tests/
    BookingWorkflowTests.cs
    Tests.csproj
```

## Машина состояний

Состояния:

- `New`
- `RoomReserved`
- `ParticipantNotified`
- `Confirmed`
- `Cancelled`
- `Compensated`

События:

- `ReserveRoom`
- `NotifyParticipant`
- `Confirm`
- `Cancel`

Основной успешный сценарий:

```text
New --ReserveRoom--> RoomReserved
RoomReserved --NotifyParticipant--> ParticipantNotified
ParticipantNotified --Confirm--> Confirmed
```

Отмена доступна из незавершенных состояний:

```text
New / RoomReserved / ParticipantNotified --Cancel--> Cancelled
```

## Идемпотентность

Каждый входящий запрос содержит `idempotencyKey`.

Для каждого процесса хранится набор уже обработанных ключей. Если событие приходит повторно с тем же `idempotencyKey`, состояние не меняется повторно, а в ответе возвращается:

```json
{
  "isDuplicate": true
}
```

## Компенсация

Компенсация демонстрируется на событии `NotifyParticipant`.

Если процесс находится в состоянии `RoomReserved`, а событие `NotifyParticipant` приходит с `simulateFailure: true`, сервис считает, что следующий шаг аварийно завершился. Тогда предыдущий результат бронирования откатывается:

```text
RoomReserved --NotifyParticipant with simulateFailure--> Compensated
```

В логах фиксируется ошибка и компенсация с `correlationId`.

## API

### Отправить событие

```http
POST /api/process/{processKey}/events
Content-Type: application/json
```

Пример:

```json
{
  "eventType": "ReserveRoom",
  "idempotencyKey": "reserve-1",
  "correlationId": "corr-001"
}
```

### Получить состояние процесса

```http
GET /api/process/{processKey}
```

### Проверить liveness

```http
GET /health/live
```

### Проверить readiness

```http
GET /health/ready
```

### Получить метрики

```http
GET /metrics
```

### Включить критическую деградацию

```http
POST /api/degradation/critical
```

После этого `/health/ready` вернет неуспешный статус.

### Отключить критическую деградацию

```http
DELETE /api/degradation/critical
```

## Примеры проверки через PowerShell

Запустить приложение:

```powershell
dotnet run --project task4_frameworks.csproj
```

По умолчанию HTTP-адрес из `Properties/launchSettings.json`:

```text
http://localhost:5227
```

Создать бронирование:

```powershell
Invoke-RestMethod `
  -Method Post `
  -Uri "http://localhost:5227/api/process/demo-room/events" `
  -ContentType "application/json" `
  -Body '{"eventType":"ReserveRoom","idempotencyKey":"reserve-1","correlationId":"corr-001"}'
```

Отправить повторное событие с тем же `idempotencyKey`:

```powershell
Invoke-RestMethod `
  -Method Post `
  -Uri "http://localhost:5227/api/process/demo-room/events" `
  -ContentType "application/json" `
  -Body '{"eventType":"ReserveRoom","idempotencyKey":"reserve-1","correlationId":"corr-002"}'
```

Проверить компенсацию:

```powershell
Invoke-RestMethod `
  -Method Post `
  -Uri "http://localhost:5227/api/process/failed-room/events" `
  -ContentType "application/json" `
  -Body '{"eventType":"ReserveRoom","idempotencyKey":"reserve-1","correlationId":"corr-003"}'

Invoke-RestMethod `
  -Method Post `
  -Uri "http://localhost:5227/api/process/failed-room/events" `
  -ContentType "application/json" `
  -Body '{"eventType":"NotifyParticipant","idempotencyKey":"notify-1","correlationId":"corr-004","simulateFailure":true}'
```

Получить состояние процесса:

```powershell
Invoke-RestMethod "http://localhost:5227/api/process/demo-room"
```

Получить метрики:

```powershell
Invoke-RestMethod "http://localhost:5227/metrics"
```

Проверить health checks:

```powershell
Invoke-RestMethod "http://localhost:5227/health/live"
Invoke-RestMethod "http://localhost:5227/health/ready"
```

## Сборка и тесты

Проверить, что проекты подключены к существующему solution:

```powershell
dotnet sln task4_frameworks.sln list
```

Ожидаемый список:

```text
task4_frameworks.csproj
Tests\Tests.csproj
```

Собрать solution:

```powershell
dotnet build task4_frameworks.sln
```

Запустить тесты:

```powershell
dotnet test task4_frameworks.sln
```

Тесты проверяют:

- успешную цепочку переходов до `Confirmed`;
- повторную доставку события;
- компенсацию при аварии шага;
- переход readiness в `Unhealthy` при критической деградации.
