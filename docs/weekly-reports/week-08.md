# Week 08 - Monitoring and Observability

## 1. Objectives
- Implement RabbitMQ queue monitoring.
- Track message processing metrics.
- Monitor History Worker health using heartbeat.
- Provide monitoring report through REST API.
- Verify event processing and persistence.

## 2. Implemented Features

### 2.1 Queue Monitoring
Monitor three RabbitMQ queues:
- supportchat.message.created
- supportchat.message.retry
- supportchat.message.deadletter

### 2.2 Message Processing Metrics
Track:
- Published
- Processed
- Failed
- Retried

### 2.3 Worker Health
- Implement Worker heartbeat.
- Monitor heartbeat status and timeout.
- Expose Worker health through REST API.

### 2.4 Monitoring REST API
- GET /api/monitoring/queues
- GET /api/monitoring/metrics
- GET /api/monitoring/worker-health
- GET /api/monitoring/report

### 2.5 ConversationClosedEvent
- Publish ConversationClosedEvent when a conversation is closed.
- History Worker consumes the event.
- Persist processed conversation events in SQLite.
- Verify persistence in ProcessedConversations.

## 3. Test Results

| Component | Result |
|---|---|
| Queue Monitoring | PASS |
| Metrics API | PASS |
| Worker Health | PASS |
| Monitoring Report | PASS |
| ConversationClosedEvent | PASS |
| SQLite Persistence | PASS |
| Build Verification | 7/7 PASS |

## 4. RabbitMQ Status

| Queue | Messages | State |
|---|---:|---|
| Main | 0 | Running |
| Retry | 0 | Running |
| Dead Letter | 1 | Running |

The remaining DLQ message was identified as an old retry test
(WEEK6_FORCE_RETRY_TEST), with retry count 3.
It was inspected and retained for traceability.

## 5. Evidence

Evidence is stored in:
docs/evidence/week8/

- queues.json
- metrics.json
- worker-health.json
- monitoring-report.json
- dlq-analysis.txt
- build-summary.txt
- week8-report.md

## 6. Conclusion

The main monitoring features and event persistence tests for Week 8
were implemented and verified successfully.

One historical retry-test message remains in the Dead Letter Queue
and is documented for traceability.

## 7. Additional Verification - 28/12/2026

### 7.1 Build Verification
All 7 project files were built successfully using individual
.csproj builds. The API was rebuilt after stopping the running
API process to release locked DLL files.

### 7.2 Live SignalR Test
- Customer and Agent connected to the same conversation.
- Both participants joined the conversation group.
- Messages were exchanged through SignalR.
- Customer received the Agent message in real time.

### 7.3 Message Persistence Check
- REST conversation history returned 7 messages.
- SQLite ProcessedEvents contained 6 corresponding records.
- 5 newly tested messages were confirmed persisted.
- One older REST message was not found in ProcessedEvents.
- Further investigation is required for complete history reconciliation.

### 7.4 Conversation Close Event
ConversationClosedEvent was published successfully.
History Worker processed the event and persisted it in
ProcessedConversations.

### 7.5 Latest Monitoring Snapshot
- Worker Health: Healthy.
- Heartbeat: Running.
- Main Queue: 0 messages, 1 consumer.
- Retry Queue: 0 messages.
- Dead Letter Queue: 1 historical test message.
- Published: 15.
- Processed: 14.
- Failed: 0.
- Retried: 0.

The remaining DLQ message was preserved for traceability.
The difference between Published and Processed remains documented
for further reconciliation.
