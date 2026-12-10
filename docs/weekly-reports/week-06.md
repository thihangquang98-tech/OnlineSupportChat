# Week 6: Message Retry and Dead Letter Queue (DLQ)

## 1. Objectives

The objectives of Week 6 are:
- Implement message retry mechanism using RabbitMQ.
- Configure Retry Queue with message TTL.
- Limit the number of retry attempts.
- Implement Dead Letter Queue (DLQ) for permanently failed messages.
- Prevent message loss during message forwarding.
- Improve reliability of asynchronous message processing.

## 2. Implementation

### 2.1. RabbitMQ Configuration

Updated `RabbitMqSettings.cs` and `appsettings.json`.

Configured:
- Main Exchange: `supportchat.events`
- Main Queue: `supportchat.message.created`
- Retry Exchange: `supportchat.retry.exchange`
- Retry Queue: `supportchat.message.retry`
- Dead Letter Exchange: `supportchat.deadletter.exchange`
- Dead Letter Queue: `supportchat.message.deadletter`

Retry configuration:
- Retry delay: 10 seconds.
- Maximum retry attempts: 3.

### 2.2. Retry Queue

Implemented a dedicated Retry Queue.

Features:
- Durable queue.
- Message TTL: 10,000 milliseconds.
- Dead Letter Exchange configured to return expired messages to the Main Exchange.
- Retry count stored in the message header `x-retry-count`.

When message processing fails:
1. The Worker publishes the message to the Retry Exchange.
2. The message waits in the Retry Queue for 10 seconds.
3. RabbitMQ automatically returns the message to the Main Queue.
4. The Worker processes the message again.

### 2.3. Dead Letter Queue

Implemented a dedicated Dead Letter Exchange and Dead Letter Queue.

When a message exceeds the maximum retry attempts:
- The Worker publishes the message to the DLQ.
- The original message is acknowledged only after successful publishing.
- Permanently failed messages are retained for later inspection.

Invalid JSON messages are also forwarded to the DLQ.

### 2.4. Message Reliability

Implemented Publisher Confirms using RabbitMQ.Client 7.3.0.

The Worker:
- Uses manual message acknowledgment.
- Acknowledges successfully processed messages.
- Acknowledges original messages only after successful forwarding to Retry Queue or DLQ.
- Requeues original messages if forwarding fails.

The existing SQLite persistence and duplicate EventId checking from Week 5 are preserved.

## 3. Testing and Verification

### 3.1. Worker Startup

Successfully started the History Worker.

Verified:
- RabbitMQ connection established.
- Main Queue declared.
- Retry Queue declared.
- Dead Letter Queue declared.
- Consumer successfully subscribed to the Main Queue.

### 3.2. Retry Mechanism Testing

Created an intentional processing failure for testing purposes.

Test message:

`WEEK6_FORCE_RETRY_TEST`

Observed results:

| Processing stage | Retry count | Result |
|---|---:|---|
| Initial processing | 0 | Sent to Retry Queue |
| First retry | 1 | Sent to Retry Queue |
| Second retry | 2 | Sent to Retry Queue |
| Third retry | 3 | Forwarded to DLQ |

Verified through Worker logs:
- Retry attempt 1/3 succeeded in forwarding.
- Retry attempt 2/3 succeeded in forwarding.
- Retry attempt 3/3 succeeded in forwarding.
- Message exceeded the retry limit and was sent to DLQ.

### 3.3. Final Verification

The Worker logged:

`exceeded retry limit. Sent to DLQ.`

The intentional failure code was subsequently removed from `Worker.cs`.

The Worker project was rebuilt successfully:

`dotnet build .\src\History.Worker\History.Worker.csproj`

Result: Build succeeded with 0 errors.

## 4. Files Modified

- `src/History.Worker/Settings/RabbitMqSettings.cs`
- `src/History.Worker/Worker.cs`
- `src/History.Worker/appsettings.json`

## 5. Conclusion

Week 6 successfully implemented and tested a message retry mechanism and Dead Letter Queue using RabbitMQ.

The system can now:
- Automatically retry failed messages.
- Wait 10 seconds between retry attempts.
- Limit retries to 3 attempts.
- Move permanently failed messages to DLQ.
- Preserve message delivery reliability through Publisher Confirms and manual acknowledgments.

The implementation improves the reliability and fault tolerance of the distributed support chat system.

## 6. Next Week

- Implement DLQ monitoring and message inspection.
- Study message recovery and manual reprocessing.
- Improve error handling and system observability.
- Continue testing distributed system reliability.