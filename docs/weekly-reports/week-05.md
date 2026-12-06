cd D:\OnlineSupportChat

@'
# Week 5: RabbitMQ History Worker and Event Persistence

## 1. Objectives

The objectives of Week 5 are:
- Implement a dedicated History Worker service.
- Share event contracts between the API and Worker.
- Consume message-created events from RabbitMQ.
- Persist processed events into a separate SQLite database.
- Prevent duplicate event processing.

## 2. Implementation

### 2.1. Shared Event Contracts

Created the `SupportChat.Contracts` class library.

Implemented `MessageCreatedEvent` with:
- EventId
- MessageId
- ConversationId
- SenderName
- Content
- CreatedAt

The API and History Worker use this shared event definition.

### 2.2. History Worker

Created the `History.Worker` .NET Worker Service.

Main responsibilities:
- Connect to RabbitMQ.
- Declare the durable topic exchange and queue.
- Bind the queue using the routing key `chat.message.created`.
- Consume messages asynchronously.
- Deserialize `MessageCreatedEvent`.
- Check whether an event has already been processed.
- Save processed events to SQLite.
- Acknowledge successfully processed messages.
- Reject invalid events and requeue messages when processing fails.

### 2.3. Event Persistence

Created a separate SQLite database:

`src/History.Worker/history.db`

Created the `ProcessedEvents` table with:
- EventId as the primary key.
- MessageId
- ConversationId
- SenderName
- Content
- CreatedAt
- ProcessedAt

An index was also created for MessageId and ProcessedAt.

### 2.4. API Integration

Added the MessagesController endpoint:

`POST /api/conversations/{conversationId}/messages`

The API:
1. Validates the message and participant.
2. Saves the message to the API database.
3. Publishes a `MessageCreatedEvent` to RabbitMQ.
4. Returns the created message to the client.

## 3. Testing and Verification

Successfully tested the message submission through Swagger.

Test message:

- ConversationId: `9a7d157d-b335-4983-8195-522e110b1991`
- MessageId: `e4fb07ea-245f-4fff-b2f7-1409d986836b`
- SenderName: `string`
- Content: `Xin chào, tôi cần hỗ trợ về dịch vụ.`

The History Worker successfully consumed the event and inserted it into `ProcessedEvents`.

Verified the record using SQLite:

```sql
SELECT EventId, MessageId, SenderName, Content, CreatedAt, ProcessedAt
FROM ProcessedEvents
ORDER BY ProcessedAt DESC;