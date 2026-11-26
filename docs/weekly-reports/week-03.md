
# WEEK 3 REPORT
## SIGNALR GROUPS AND MESSAGE MANAGEMENT

**Project:** Online Support Chat System  
**Topic:** Đề tài 16 – Hệ thống chat hỗ trợ trực tuyến  
**Week:** 03  
**Technology:** C#, ASP.NET Core 9, SignalR, Entity Framework Core, SQLite  
**Repository:** OnlineSupportChat

---

## 1. Mục tiêu tuần 3

Trong tuần 3, dự án tập trung phát triển chức năng quản lý tin nhắn và phân chia các kết nối SignalR theo từng phiên hỗ trợ.

Các mục tiêu chính:

- Xây dựng thực thể Message để lưu trữ thông tin tin nhắn.
- Thiết lập quan hệ giữa Conversation và Message.
- Sử dụng Entity Framework Core để quản lý dữ liệu tin nhắn trong SQLite.
- Xây dựng ChatService để xử lý nghiệp vụ gửi tin nhắn.
- Sử dụng SignalR Groups để phân chia người tham gia theo từng phiên hỗ trợ.
- Đảm bảo tin nhắn chỉ được gửi đến những người thuộc cùng một phiên.
- Kiểm tra tính hợp lệ của ParticipantId trước khi cho phép gửi tin nhắn.

## 2. Nội dung triển khai

### 2.1. Xây dựng Message Entity

Tạo lớp Message trong thư mục Models để biểu diễn một tin nhắn trong hệ thống.

Các thuộc tính chính:

| Thuộc tính | Kiểu dữ liệu | Ý nghĩa |
|---|---|---|
| Id | Guid | Mã định danh tin nhắn |
| ConversationId | Guid | Mã phiên hỗ trợ |
| Conversation | Conversation | Phiên hỗ trợ chứa tin nhắn |
| SenderName | string | Tên người gửi |
| Content | string | Nội dung tin nhắn |
| SentAt | DateTime | Thời điểm gửi tin nhắn |

Mỗi tin nhắn thuộc về một phiên hỗ trợ cụ thể. Một phiên hỗ trợ có thể chứa nhiều tin nhắn.

### 2.2. Cấu hình Entity Framework Core

Cập nhật ChatDbContext để quản lý bảng Messages trong SQLite.

Các công việc đã thực hiện:

- Khai báo DbSet<Message>.
- Thiết lập khóa chính Id.
- Thiết lập khóa ngoại ConversationId.
- Thiết lập quan hệ một-nhiều giữa Conversation và Message.
- Cấu hình xóa dữ liệu liên quan theo phiên hỗ trợ.
- Tạo chỉ mục trên ConversationId và SentAt để hỗ trợ truy vấn tin nhắn theo phiên và thời gian.

Tạo migration:

`AddMessagesTable`

Sau đó cập nhật cơ sở dữ liệu bằng Entity Framework Core.

Kết quả: Bảng Messages được tạo thành công trong SQLite.

### 2.3. Xây dựng ChatService

Tạo hai thành phần:

- IChatService: định nghĩa phương thức xử lý gửi tin nhắn.
- ChatService: triển khai nghiệp vụ gửi tin nhắn.

Phương thức chính:

`SendMessageAsync(conversationId, participantId, content)`

Các bước xử lý:

1. Kiểm tra nội dung tin nhắn không được để trống.
2. Kiểm tra nội dung không vượt quá 2000 ký tự.
3. Kiểm tra phiên hỗ trợ có tồn tại.
4. Không cho phép gửi tin nhắn trong phiên đã đóng.
5. Kiểm tra người gửi có thuộc phiên hỗ trợ hay không.
6. Tạo đối tượng Message.
7. Lưu tin nhắn vào SQLite bằng Entity Framework Core.
8. Trả về thông tin tin nhắn vừa tạo.

### 2.4. Triển khai SignalR Groups

Cập nhật ChatHub để sử dụng SignalR Groups thay cho cơ chế gửi tin nhắn đến tất cả kết nối.

Tên Group được tạo theo ConversationId:

`conversation-{ConversationId}`

Ví dụ:

- Phiên hỗ trợ Alice: conversation-e500a81b-294f-470f-9a76-e994268cce34
- Phiên hỗ trợ Bob: conversation-27e361f4-b0d9-4665-a2cf-d324df0b4f97

Các phương thức chính:

**JoinConversation**

- Kiểm tra phiên hỗ trợ tồn tại.
- Kiểm tra phiên chưa đóng.
- Kiểm tra ParticipantId thuộc phiên hỗ trợ.
- Thêm kết nối SignalR vào Group tương ứng.
- Lưu ParticipantId đã xác nhận trong Context.Items của kết nối.

**SendMessage**

- Kiểm tra kết nối đã tham gia phiên.
- Kiểm tra ParticipantId gửi tin nhắn khớp với ParticipantId đã tham gia.
- Gọi ChatService để xử lý và lưu tin nhắn.
- Gửi sự kiện ReceiveMessage đến Group tương ứng.

**LeaveConversation**

- Xóa kết nối khỏi Group.
- Xóa thông tin ParticipantId khỏi Context.Items.

### 2.5. Kiểm tra ParticipantId

Bổ sung cơ chế kiểm tra ParticipantId trong ChatHub.

Khi một kết nối tham gia phiên hỗ trợ, hệ thống lưu ParticipantId đã xác nhận trong Context.Items.

Khi gửi tin nhắn, hệ thống đối chiếu ParticipantId được cung cấp với ParticipantId đã lưu.

Nếu hai giá trị không khớp, hệ thống từ chối yêu cầu và trả về HubException.

Cơ chế này giúp ngăn một kết nối đã tham gia phiên bằng một ParticipantId gửi tin nhắn bằng ParticipantId khác.

Lưu ý: Đây là kiểm tra tính nhất quán ParticipantId ở mức kết nối SignalR, chưa thay thế cơ chế xác thực người dùng bằng tài khoản và token.

## 3. Kiểm thử hệ thống

### 3.1. Kiểm thử các Client trong cùng phiên

Khởi chạy ba Client:

| Client | Người tham gia | Conversation |
|---|---|---|
| Client 1 | Alice | Phiên Alice |
| Client 2 | SupportAgent | Phiên Alice |
| Client 3 | Bob | Phiên Bob |

Kết quả:

Khi Alice gửi tin nhắn:
- Alice nhận được tin nhắn.
- SupportAgent nhận được tin nhắn.
- Bob không nhận được tin nhắn.

Khi Bob gửi tin nhắn:
- Bob nhận được tin nhắn.
- Alice không nhận được tin nhắn.
- SupportAgent không nhận được tin nhắn.

**Kết luận:** SignalR Groups hoạt động đúng. Các phiên hỗ trợ được cách ly độc lập và tin nhắn không bị phát tán sang phiên khác.

### 3.2. Kiểm thử ParticipantId không khớp

Thực hiện kiểm thử với thông tin:

**ConversationId của Alice:**

`e500a81b-294f-470f-9a76-e994268cce34`

**ParticipantId đăng nhập của Alice:**

`a6ac726e-df9a-4df4-851f-7529b973059c`

**ParticipantId dùng để gửi tin nhắn (Bob):**

`d6b4511a-4c0a-4329-95e1-8f82f5df080d`

Kết quả:

- Client kết nối SignalR thành công.
- Alice tham gia phiên hỗ trợ thành công.
- Khi sử dụng ParticipantId của Bob để gửi tin nhắn, Server từ chối yêu cầu.
- Hệ thống trả về thông báo:

`ParticipantId không khớp với người tham gia đã đăng nhập vào phiên.`

**Kết luận:** Cơ chế kiểm tra ParticipantId hoạt động đúng theo thiết kế.

### 3.3. Kiểm tra Build

Đã thực hiện build dự án API và Client Test.

Kết quả:
- SupportChat.Api: Build succeeded.
- SupportChat.ClientTest: Build succeeded.

Không còn lỗi biên dịch trong hai dự án.

## 4. Kết quả đạt được

Sau tuần 3, hệ thống đã hoàn thành các nội dung:

1. Xây dựng Message Entity.
2. Tạo bảng Messages trong SQLite.
3. Thiết lập quan hệ Conversation – Message.
4. Xây dựng IChatService và ChatService.
5. Lưu tin nhắn vào cơ sở dữ liệu.
6. Triển khai SignalR Groups theo ConversationId.
7. Gửi và nhận tin nhắn trong từng phiên hỗ trợ.
8. Ngăn tin nhắn giữa các phiên bị gửi nhầm.
9. Kiểm tra ParticipantId trước khi gửi tin nhắn.
10. Kiểm thử nhiều Client đồng thời.

## 5. Hạn chế và nội dung chưa triển khai

Một số nội dung chưa được triển khai trong tuần này:

- Chưa tích hợp RabbitMQ để truyền sự kiện tin nhắn.
- Chưa xây dựng History Worker để tiêu thụ sự kiện.
- Chưa triển khai cơ chế ACK và xử lý tin nhắn trùng lặp.
- Chưa xây dựng API truy vấn lịch sử tin nhắn có phân trang.
- Chưa triển khai xác thực người dùng thực tế bằng tài khoản và token.

Các nội dung này sẽ được tiếp tục trong những tuần tiếp theo.

## 6. Kế hoạch tuần 4

**Chủ đề: Tích hợp RabbitMQ và Message Publisher**

Nội dung dự kiến:

- Tìm hiểu kiến trúc Message Queue và RabbitMQ.
- Tìm hiểu Exchange, Queue và Binding.
- Tìm hiểu cơ chế Producer và Consumer.
- Xây dựng kết nối RabbitMQ trong ứng dụng ASP.NET Core.
- Xây dựng Message Publisher.
- Phát sự kiện tin nhắn lên RabbitMQ sau khi xử lý gửi tin nhắn.
- Kiểm tra sự kiện được publish thành công.

Mục tiêu: Hoàn thiện bước truyền sự kiện tin nhắn từ Chat Service đến RabbitMQ, chuẩn bị cho History Worker ở tuần 5.

---

**Tổng kết:** Tuần 3 đã hoàn thành việc quản lý tin nhắn và phân chia kết nối theo phiên hỗ trợ bằng SignalR Groups. Các kiểm thử thực tế cho thấy hệ thống gửi tin nhắn đúng phiên và từ chối ParticipantId không khớp. Đây là nền tảng để tiếp tục tích hợp RabbitMQ trong tuần 4.
