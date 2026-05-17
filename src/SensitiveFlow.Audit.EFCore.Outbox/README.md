# SensitiveFlow.Audit.EFCore.Outbox

Outbox pattern implementation for reliable audit record publishing to external systems.

## Main Components

### Outbox Table
- **`AuditOutbox`** — Table for pending audit records
  - Transactional consistency (same commit as entity changes)
  - Background processor publishes to event bus

### Outbox Processor
- **`OutboxProcessor`** — Background job that publishes records
  - Retries on failure
  - Idempotent processing
  - Supports Kafka, RabbitMQ, Azure Service Bus

## Pattern

```
Entity Change
    ↓
Create AuditRecord → Write to Outbox table
    ↓
Commit transaction (both entity + outbox)
    ↓
OutboxProcessor (background)
    ├─ Reads from Outbox
    ├─ Publishes to event bus
    └─ Marks as processed
```

## Benefits

- Guaranteed delivery (at-least-once)
- No audit loss due to network failures
- Decoupled from external systems

## Advanced Features

### Event Filtering
- **`EventRoutingOptions`** — Route different record types to different topics
  - Case-insensitive type matching
  - Configurable default topic
  - Dynamic topic resolution

### Dead Letter Queue
- **`DeadLetterQueueOptions`** & **`DeadLetterQueueEntry`** — Handle permanently failed records
  - Configurable max retry attempts
  - Exponential backoff with customizable multiplier
  - Optional exception details for debugging
  - Separate DLQ topic for failed messages

### Backpressure Handling
- **`BackpressurePolicy`** & **`BackpressureManager`** — Prevent downstream overload
  - Adaptive backpressure with high/low water marks
  - Batch size and concurrency limits
  - Configurable inter-batch delays
  - Automatic pause/resume based on queue size
