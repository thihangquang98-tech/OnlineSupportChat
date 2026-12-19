# Week 7 – DLQ Monitoring & Message Recovery

## 1. Objectives

Build a command-line tool to monitor and recover messages from RabbitMQ Dead Letter Queue (DLQ).

## 2. Implemented Features

### 2.1 DLQ Status
- Check the number of messages in the Dead Letter Queue.
- Display queue name, message count and consumer count.
- Use passive queue declaration without consuming messages.

### 2.2 Message Inspection
- Retrieve a message from DLQ using manual acknowledgement.
- Display message body, headers, MessageId, exchange and routing key.
- Reject and requeue the inspected message to preserve it in DLQ.

### 2.3 Message Replay
- Retrieve a failed message from DLQ.
- Republish it to the Main Exchange.
- Reset `x-retry-count` to 0.
- Enable Publisher Confirms.
- ACK the original DLQ message only after successful publishing.
- Requeue the original message if publishing fails.

## 3. Reliability and Data Safety

- Manual ACK is used to prevent message loss.
- Publisher Confirms help verify successful publishing.
- The original EventId is preserved during replay.
- SQLite EventId primary key supports duplicate-event detection.
- Invalid JSON messages should only be replayed after their payload is corrected.

## 4. Testing Results

| Test | Expected Result | Actual Result |
|---|---|---|
| DLQ status | Display queue information | Passed |
| DLQ inspect | Display message without deleting it | Passed |
| Message replay | Republish to Main Exchange | Passed |
| Retry count reset | Set retry count to 0 | Passed |
| Original DLQ message | ACK after successful publish | Passed |
| DLQ after replay | Message count becomes 0 | Passed |

Test message:
- SenderName: `DLQ-Test`
- Content: `Week 7 - Test message recovery`
- Initial retry count: 3
- Replay retry count: 0

## 5. Conclusion

Week 7 implemented DLQ monitoring and message recovery through History.DlqTool.

The status, inspect and replay commands were executed successfully. RabbitMQ confirmed that the replayed message was routed to the Main Exchange and the original DLQ message was acknowledged.

The final DLQ status showed zero messages.

The next step is to complete end-to-end verification that History.Worker consumes the replayed event and persists it in SQLite.
