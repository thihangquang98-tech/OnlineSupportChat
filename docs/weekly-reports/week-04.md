# WEEK 4 REPORT
## RABBITMQ AND MESSAGE PUBLISHER

**Project:** Online Support Chat System
**Topic:** Đề tài 16 – Hệ thống chat hỗ trợ trực tuyến
**Week:** 04
**Technology:** C#, ASP.NET Core 9, SignalR, RabbitMQ 4, RabbitMQ.Client 7.3.0, Entity Framework Core, SQLite, Docker
**Repository:** OnlineSupportChat

---

## 1. Mục tiêu tuần 4

Trong tuần 4, dự án tập trung tích hợp RabbitMQ vào hệ thống Online Support Chat để truyền tải sự kiện khi có tin nhắn mới.

Các mục tiêu chính:

- Tìm hiểu kiến trúc Message Queue và RabbitMQ.
- Cài đặt và cấu hình RabbitMQ bằng Docker.
- Tìm hiểu Exchange, Queue và Binding.
- Xây dựng RabbitMQ Publisher trong ASP.NET Core.
- Tích hợp Publisher vào ChatService.
- Phát sự kiện MessageCreatedEvent sau khi lưu tin nhắn thành công.
- Kiểm thử quá trình truyền sự kiện từ ứng dụng đến RabbitMQ.

## 2. Nội dung triển khai

### 2.1. Cài đặt RabbitMQ bằng Docker

Sử dụng Docker để chạy RabbitMQ với Management Plugin.

Container:

`supportchat-rabbitmq`

Các cổng được sử dụng:

| Port | Chức năng |
|---|---|
| 5672 | Kết nối AMQP từ ứng dụng |
| 15672 | RabbitMQ Management Web UI |

Sử dụng volume Docker để lưu trữ dữ liệu RabbitMQ.

RabbitMQ Management được truy cập thông qua địa chỉ:

`http://localhost:15672`

Kết quả: RabbitMQ khởi động thành công và có thể quản lý thông qua giao diện web.

### 2.2. Cấu hình Exchange, Queue và Binding

Tạo các thành phần trong RabbitMQ Management:

**Exchange**

| Thuộc tính | Giá trị |
|---|---|
| Name | supportchat.events |
| Type | topic |
| Durable | true |

**Queue**

| Thuộc tính | Giá trị |
|---|---|
| Name | supportchat.message.created |
| Type | classic |
| Durable | true |
| Auto Delete | false |

**Binding**

| Thuộc tính | Giá trị |
|---|---|
| Exchange | supportchat.events |
| Queue | supportchat.message.created |
| Routing Key | chat.message.created |

Exchange nhận sự kiện từ Publisher và định tuyến đến Queue thông qua Routing Key.

### 2.3. Cài đặt RabbitMQ.Client

Cài đặt thư viện RabbitMQ.Client phiên bản 7.3.0 cho dự án SupportChat.Api.

Thư viện được sử dụng để:

- Tạo kết nối đến RabbitMQ.
- Tạo Channel.
- Khai báo và sử dụng Exchange.
- Publish message lên RabbitMQ.
- Gửi dữ liệu sự kiện dưới định dạng JSON.

### 2.4. Cấu hình RabbitMQ trong ASP.NET Core

Tạo lớp:

`Settings/RabbitMqSettings.cs`

Lớp cấu hình chứa các thông tin:

- HostName
- Port
- UserName
- Password
- VirtualHost
- Exchange
- RoutingKey

Thông tin cấu hình được đọc từ phần RabbitMq trong appsettings.json.

Mật khẩu RabbitMQ được lưu bằng .NET User Secrets thay vì ghi trực tiếp vào appsettings.json.

Đăng ký cấu hình bằng Options Pattern trong Program.cs.

Đăng ký Publisher thông qua Dependency Injection:

`builder.Services.AddSingleton<IRabbitMqPublisher, RabbitMqPublisher>();`

### 2.5. Xây dựng MessageCreatedEvent

Tạo lớp:

`Events/MessageCreatedEvent.cs`

Lớp này biểu diễn sự kiện khi một tin nhắn mới được tạo.

Các thuộc tính:

| Thuộc tính | Kiểu dữ liệu | Ý nghĩa |
|---|---|---|
| EventId | Guid | Mã định danh sự kiện |
| MessageId | Guid | Mã tin nhắn |
| ConversationId | Guid | Mã phiên hỗ trợ |
| SenderName | string | Tên người gửi |
| Content | string | Nội dung tin nhắn |
| CreatedAt | DateTime | Thời điểm tạo sự kiện |

EventId được thiết kế để hỗ trợ nhận diện sự kiện và xử lý trùng lặp trong History Worker ở tuần tiếp theo.

### 2.6. Xây dựng RabbitMQ Publisher

Tạo hai thành phần:

- IRabbitMqPublisher: định nghĩa hợp đồng publish sự kiện.
- RabbitMqPublisher: triển khai chức năng gửi sự kiện đến RabbitMQ.

Phương thức chính:

`PublishMessageCreatedAsync(messageEvent, cancellationToken)`

Publisher thực hiện tuần tự:

1. Kết nối đến RabbitMQ.
2. Tạo Channel.
3. Chuẩn bị nội dung sự kiện.
4. Chuyển đối tượng MessageCreatedEvent thành JSON.
5. Publish message đến Exchange `supportchat.events`.
6. Sử dụng Routing Key `chat.message.created`.

Message được cấu hình dạng JSON và sử dụng chế độ Persistent để yêu cầu RabbitMQ lưu message bền vững.

### 2.7. Tích hợp Publisher vào ChatService

Cập nhật ChatService để nhận IRabbitMqPublisher thông qua Dependency Injection.

Luồng xử lý gửi tin nhắn:

1. Kiểm tra nội dung tin nhắn.
2. Kiểm tra Conversation tồn tại và chưa đóng.
3. Kiểm tra Participant thuộc Conversation.
4. Tạo đối tượng Message.
5. Lưu Message vào SQLite bằng Entity Framework Core.
6. Tạo đối tượng MessageCreatedEvent.
7. Gọi RabbitMQ Publisher để publish sự kiện.
8. Trả về tin nhắn đã lưu.

Việc publish sự kiện được thực hiện sau khi SaveChangesAsync hoàn thành.

### 2.8. Giữ nguyên chức năng SignalR

ChatHub tiếp tục sử dụng ChatService để xử lý gửi tin nhắn.

Sau khi ChatService hoàn thành, ChatHub gửi sự kiện ReceiveMessage đến các kết nối thuộc Group tương ứng.

Như vậy, hệ thống có hai luồng xử lý:

- SignalR: truyền tin nhắn theo thời gian thực đến các Client.
- RabbitMQ: truyền sự kiện tin nhắn đến Queue để các dịch vụ nền xử lý độc lập.

## 3. Kiểm thử hệ thống

### 3.1. Kiểm tra RabbitMQ

Kiểm tra Docker Container:

`supportchat-rabbitmq`

Kết quả: Container hoạt động và các cổng 5672, 15672 được ánh xạ thành công.

Kiểm tra Exchange:

`supportchat.events`

Kiểm tra Queue:

`supportchat.message.created`

Kiểm tra Binding:

`chat.message.created`

Kết quả: Exchange, Queue và Binding được tạo thành công trên RabbitMQ Management.

### 3.2. Kiểm tra Build

Chạy lệnh:

`dotnet build .\src\SupportChat.Api\SupportChat.Api.csproj`

Kết quả:

- SupportChat.Api: Build succeeded.
- Không có lỗi biên dịch.

### 3.3. Kiểm thử SignalR Client

Tạo chương trình kiểm thử riêng tại:

`tools/SignalRTest`

Cài đặt thư viện:

`Microsoft.AspNetCore.SignalR.Client` phiên bản 9.0.0.

Sử dụng Conversation đang hoạt động của Alice.

**ConversationId:**

`e500a81b-294f-470f-9a76-e994268cce34`

**ParticipantId của Alice:**

`a6ac726e-df9a-4df4-851f-7529b973059c`

Thực hiện các thao tác:

1. Kết nối đến SignalR Hub tại `/chatHub`.
2. Gọi JoinConversation.
3. Gọi SendMessage.
4. Nhận sự kiện ReceiveMessage.

Kết quả:

- Kết nối SignalR thành công.
- Tham gia Conversation thành công.
- Gửi tin nhắn thành công.
- Client nhận được sự kiện ReceiveMessage.

Tin nhắn kiểm thử:

`Xin chao! Day la tin nhan kiem thu RabbitMQ Week 4.`

MessageId:

`54052118-f9f6-41d9-a617-5220b25f32a1`

Sender:

`Alice`

### 3.4. Kiểm tra sự kiện trên RabbitMQ

Sau khi gửi tin nhắn bằng SignalR Client, truy cập RabbitMQ Management.

Mở Queue:

`supportchat.message.created`

Sử dụng chức năng Get messages để kiểm tra nội dung message.

Kết quả quan sát:

- Queue nhận được message.
- Routing Key là `chat.message.created`.
- Message Type là `MessageCreatedEvent`.
- Delivery Mode là 2 (Persistent).
- Content Type là `application/json`.
- Payload chứa thông tin MessageId, ConversationId, SenderName, Content và CreatedAt.

Nội dung tin nhắn trong payload khớp với nội dung đã gửi từ SignalR Client.

**Kết luận:** RabbitMQ Publisher đã publish sự kiện thành công và Exchange đã định tuyến message đến Queue tương ứng.

## 4. Kết quả đạt được

Sau tuần 4, hệ thống đã hoàn thành:

1. Cài đặt RabbitMQ bằng Docker.
2. Cấu hình RabbitMQ Management.
3. Tạo Topic Exchange.
4. Tạo Queue và Binding.
5. Cài đặt RabbitMQ.Client 7.3.0.
6. Xây dựng RabbitMqSettings.
7. Xây dựng MessageCreatedEvent.
8. Xây dựng IRabbitMqPublisher.
9. Xây dựng RabbitMqPublisher.
10. Đăng ký Publisher bằng Dependency Injection.
11. Tích hợp Publisher vào ChatService.
12. Kiểm thử gửi và nhận tin nhắn bằng SignalR.
13. Xác nhận sự kiện MessageCreatedEvent được chuyển đến RabbitMQ Queue.

## 5. Hạn chế và nội dung chưa triển khai

Một số nội dung chưa được triển khai:

- Chưa xây dựng Consumer để đọc message từ RabbitMQ.
- Chưa xây dựng History Worker chạy nền.
- Chưa triển khai ACK/NACK và cơ chế xử lý lỗi của Consumer.
- Chưa triển khai cơ chế chống xử lý trùng lặp bằng EventId.
- Chưa triển khai Transactional Outbox để đảm bảo nhất quán giữa SQLite và RabbitMQ.
- Chưa xây dựng API truy vấn lịch sử tin nhắn có phân trang.

Lưu ý: Việc lưu tin nhắn vào SQLite và publish sự kiện hiện được thực hiện bằng hai thao tác riêng biệt. Vì vậy, hệ thống chưa đảm bảo tính nguyên tử giữa hai thao tác này.

## 6. Kế hoạch tuần 5

**Chủ đề: RabbitMQ Consumer và History Worker**

Nội dung dự kiến:

- Xây dựng Worker Service.
- Kết nối Worker với RabbitMQ.
- Consume message từ Queue `supportchat.message.created`.
- Deserialize MessageCreatedEvent.
- Xử lý và lưu lịch sử tin nhắn.
- Triển khai ACK/NACK.
- Xử lý lỗi và tránh xử lý trùng lặp bằng EventId.

Mục tiêu: Xây dựng dịch vụ nền có khả năng tiếp nhận và xử lý các sự kiện tin nhắn được gửi từ SupportChat.Api.

---

**Tổng kết:** Tuần 4 đã hoàn thành việc tích hợp RabbitMQ Publisher vào hệ thống Online Support Chat. Kiểm thử thực tế xác nhận tin nhắn được lưu vào SQLite, truyền đến Client thông qua SignalR và sự kiện MessageCreatedEvent được publish thành công đến RabbitMQ Queue. Đây là nền tảng để triển khai RabbitMQ Consumer và History Worker trong tuần 5.
