# WEEK 8 - MONITORING AND OBSERVABILITY REPORT

## 1. Queue Monitoring

- Overall status: Healthy
- Total queues: 3

| Queue | Messages | Consumers | State |
|---|---:|---:|---|
| Main | 0 | 1 | running |
| Retry | 0 | 0 | running |
| Dead Letter | 1 | 0 | running |

## 2. Message Processing Metrics

| Metric | Value |
|---|---:|
| Published | 8 |
| Processed | 7 |
| Failed | 0 |
| Retried | 0 |

## 3. Worker Health

- Worker: History.Worker
- Status: Healthy
- Heartbeat: Running
- Queue: supportchat.message.created
- Consumers: 1
- Heartbeat timeout: 30 seconds

## 4. ConversationClosedEvent Verification

ConversationId: 9e7863d9-e30e-43ee-87a0-aa4d2d0d77ea

SQLite verification:
- ProcessedConversations table exists.
- Matching records: 1
- EventId matches ConversationId.
- ClosedAt and ProcessedAt were persisted.

Result: PASS.

## 5. Dead Letter Queue Investigation

The remaining DLQ message was identified as an old retry test:

- Content: WEEK6_FORCE_RETRY_TEST
- Retry count: 3
- Exchange: supportchat.deadletter.exchange
- Routing key: chat.message.deadletter

The message was inspected with requeue enabled and remains in the DLQ.
It was not purged or deleted.

## 6. Evidence Files

- queues.json
- metrics.json
- worker-health.json
- monitoring-report.json
- dlq-analysis.txt

## 7. Conclusion

The Week 8 monitoring endpoints, queue monitoring, worker heartbeat,
message metrics, monitoring report, and ConversationClosedEvent
persistence were verified through the recorded tests.

One historical retry-test message remains in the DLQ and is documented
for traceability. It should not be treated as an unexplained production
message.
