# Online Support Chat

Hệ thống chat hỗ trợ trực tuyến giữa khách hàng và nhân viên hỗ trợ, được xây dựng bằng **C# và .NET 9**. Dự án sử dụng ASP.NET Core Web API, SignalR, RabbitMQ và SQLite để xử lý giao tiếp thời gian thực, truyền tải sự kiện và lưu trữ lịch sử hội thoại.

## 1. Giới thiệu

Online Support Chat cho phép khách hàng tạo cuộc trò chuyện, nhân viên tham gia hỗ trợ và hai bên trao đổi tin nhắn theo thời gian thực.

Hệ thống sử dụng kiến trúc hướng sự kiện (Event-Driven Architecture): API phát sự kiện vào RabbitMQ, History Worker tiếp nhận và lưu lịch sử vào SQLite. Hệ thống cũng có cơ chế Retry, Dead Letter Queue (DLQ) và các API Monitoring để theo dõi hoạt động.

## 2. Công nghệ sử dụng

- C# / .NET 9
- ASP.NET Core Web API
- Entity Framework Core
- SQLite
- SignalR
- RabbitMQ
- Docker
- Swagger / OpenAPI
- PowerShell

## 3. Chức năng chính

### Quản lý cuộc trò chuyện
- Tạo cuộc trò chuyện.
- Lấy danh sách và xem chi tiết cuộc trò chuyện.
- Cho phép nhân viên tham gia.
- Quản lý trạng thái Waiting, Active và Closed.
- Đóng cuộc trò chuyện.
- Không cho phép gửi tin nhắn khi cuộc trò chuyện đã đóng.

### Chat thời gian thực
- Giao tiếp hai chiều thông qua SignalR.
- Quản lý kết nối theo từng nhóm cuộc trò chuyện.
- Kiểm tra người tham gia trước khi gửi tin nhắn.
- Phát tin nhắn đến các thành viên trong cùng cuộc trò chuyện.

### Xử lý sự kiện với RabbitMQ
- Publish sự kiện `MessageCreatedEvent`.
- Publish sự kiện `ConversationClosedEvent`.
- History Worker consume sự kiện từ Main Queue.
- Lưu lịch sử tin nhắn và sự kiện đóng hội thoại vào SQLite.
- Hỗ trợ xử lý idempotent để tránh lưu trùng sự kiện.
- Có Retry Queue và Dead Letter Queue.
- Cấu hình retry tối đa 3 lần, với thời gian chờ 10 giây.

### Monitoring và Logging
- Theo dõi Main Queue, Retry Queue và DLQ.
- Theo dõi số lượng sự kiện Published, Processed, Failed và Retried.
- Kiểm tra trạng thái hoạt động của Worker thông qua Heartbeat.
- Cung cấp báo cáo Monitoring tổng hợp.

## 4. Kiến trúc và cấu trúc dự án

```text
OnlineSupportChat/
├── src/
│   ├── SupportChat.Api/
│   ├── SupportChat.Contracts/
│   ├── SupportChat.Monitoring/
│   ├── History.Worker/
│   └── History.DlqTool/
├── tests/
│   └── SupportChat.ClientTest/
├── tools/
│   └── SignalRTest/
├── docs/
│   ├── evidence/
│   │   └── week8/
│   ├── screenshots/
│   └── weekly-reports/
│       ├── week-01.md
│       ├── ...
│       └── week-08.md
└── README.md
```

**Các thành phần:**

| Thành phần | Vai trò |
|---|---|
| SupportChat.Api | REST API và SignalR Hub |
| SupportChat.Contracts | Định nghĩa các sự kiện và hợp đồng dữ liệu |
| SupportChat.Monitoring | Theo dõi metrics và trạng thái hệ thống |
| History.Worker | Consume sự kiện và lưu lịch sử |
| History.DlqTool | Kiểm tra và quản lý thông điệp trong DLQ |
| SupportChat.ClientTest | Công cụ kiểm thử SignalR |
| SignalRTest | Công cụ kiểm thử kết nối SignalR |

## 5. Yêu cầu môi trường

- Windows 10 hoặc Windows 11.
- .NET SDK 9.0.
- Docker Desktop.
- PowerShell.
- RabbitMQ được khởi chạy và cấu hình theo dự án.

**Cấu hình RabbitMQ đang sử dụng:**

| Thành phần | Giá trị |
|---|---|
| Host | localhost |
| AMQP Port | 5674 |
| Management Port | 15674 |
| Virtual Host | / |
| Main Queue | supportchat.message.created |
| Retry Queue | supportchat.message.retry |
| DLQ | supportchat.message.deadletter |

Thông tin xác thực RabbitMQ được lưu trong .NET User Secrets, không lưu mật khẩu trong Git.

## 6. Cài đặt và chạy dự án

### Bước 1. Build API

Mở PowerShell tại thư mục dự án:

```powershell
cd D:\OnlineSupportChat

dotnet build .\src\SupportChat.Api\SupportChat.Api.csproj
```

### Bước 2. Khởi động API

Mở terminal PowerShell thứ nhất:

```powershell
cd D:\OnlineSupportChat

$env:ASPNETCORE_ENVIRONMENT = "Development"
$env:ASPNETCORE_URLS = "http://localhost:5063"

dotnet run --project .\src\SupportChat.Api\SupportChat.Api.csproj
```

Swagger:

http://localhost:5063/swagger

### Bước 3. Khởi động History Worker

Mở terminal PowerShell thứ hai:

```powershell
cd D:\OnlineSupportChat

dotnet run --project .\src\History.Worker\History.Worker.csproj
```

Giữ terminal này mở để Worker tiếp tục consume sự kiện từ RabbitMQ.

### Bước 4. Kiểm tra DLQ Tool

Mở terminal khác:

```powershell
cd D:\OnlineSupportChat

dotnet run --project .\src\History.DlqTool\History.DlqTool.csproj -- status
```

Có thể sử dụng lệnh `inspect` để kiểm tra thông điệp trong DLQ.

## 7. Danh sách API

### Conversation API

| Method | Endpoint | Chức năng |
|---|---|---|
| GET | `/api/Conversations` | Lấy danh sách cuộc trò chuyện |
| POST | `/api/Conversations` | Tạo cuộc trò chuyện |
| GET | `/api/Conversations/{id}` | Xem chi tiết |
| POST | `/api/Conversations/{id}/join` | Nhân viên tham gia |
| POST | `/api/Conversations/{id}/close` | Đóng cuộc trò chuyện |
| POST | `/api/conversations/{conversationId}/messages` | Gửi tin nhắn |
| GET | `/api/conversations/{id}/messages` | Truy xuất lịch sử tin nhắn |

### SignalR

- Hub: `/chatHub`
- Sử dụng các thao tác JoinConversation, LeaveConversation và SendMessage.
- Các thành viên trong cùng cuộc trò chuyện được quản lý bằng SignalR Group.

### Monitoring API

| Method | Endpoint | Chức năng |
|---|---|---|
| GET | `/api/monitoring/queues` | Theo dõi trạng thái các Queue |
| GET | `/api/monitoring/metrics` | Xem các chỉ số xử lý |
| GET | `/api/monitoring/worker-health` | Kiểm tra sức khỏe Worker |
| GET | `/api/monitoring/report` | Báo cáo Monitoring tổng hợp |

## 8. Trạng thái cuộc trò chuyện

| Trạng thái | Ý nghĩa |
|---|---|
| Waiting | Đang chờ nhân viên hỗ trợ |
| Active | Đang được hỗ trợ |
| Closed | Cuộc trò chuyện đã đóng |

## 9. Báo cáo và minh chứng

Báo cáo tiến độ theo tuần:

- `docs/weekly-reports/week-01.md`
- `docs/weekly-reports/week-02.md`
- `docs/weekly-reports/week-03.md`
- `docs/weekly-reports/week-04.md`
- `docs/weekly-reports/week-05.md`
- `docs/weekly-reports/week-06.md`
- `docs/weekly-reports/week-07.md`
- `docs/weekly-reports/week-08.md`

Minh chứng kiểm thử và Monitoring:

- `docs/screenshots/`
- `docs/evidence/week8/`

## 10. Kết quả kiểm thử và trạng thái dự án

### 10.1. Build Verification - 28/12/2026

Đã build thành công 7/7 project `.csproj`:

- SupportChat.Contracts
- SupportChat.Monitoring
- SupportChat.Api
- History.Worker
- History.DlqTool
- SupportChat.ClientTest
- SignalRTest

Repository hiện không chứa file `.sln` hoặc `.slnx`, vì vậy các project được build trực tiếp.

### 10.2. Functional Testing

- REST API quản lý cuộc trò chuyện.
- SignalR kết nối Customer và Agent.
- Hai phía trao đổi tin nhắn thời gian thực qua cùng Conversation Group.
- REST API truy xuất lịch sử tin nhắn.
- RabbitMQ publish và History Worker consume sự kiện.
- ConversationClosedEvent được xử lý và lưu vào SQLite ProcessedConversations.

Kết quả kiểm tra lịch sử của cuộc trò chuyện demo ngày 28/12/2026:
- REST API trả về 7 tin nhắn.
- SQLite ProcessedEvents có 6 bản ghi tương ứng.
- 5 tin nhắn kiểm thử mới được xác nhận có trong SQLite.
- Còn một bản ghi lịch sử cũ chưa tìm thấy trong ProcessedEvents; cần kiểm tra bổ sung trước khi kết luận đồng bộ toàn bộ lịch sử.

### 10.3. Monitoring Status - 28/12/2026

- API: Running tại `localhost:5063`.
- RabbitMQ: `localhost:5674`.
- Worker Health: Healthy.
- Heartbeat: Running.
- Main Queue: Running, 0 message, 1 consumer.
- Retry Queue: Running, 0 message.
- Dead Letter Queue: Running, còn 1 thông điệp kiểm thử lịch sử.

Metrics tại lần kiểm tra gần nhất:
- Published: 15.
- Processed: 14.
- Failed: 0.
- Retried: 0.

Sự chênh lệch Published và Processed được ghi nhận để tiếp tục đối chiếu; không kết luận mất sự kiện chỉ dựa trên hai chỉ số tổng hợp.

### 10.4. Retry và Dead Letter Queue

Thông điệp `WEEK6_FORCE_RETRY_TEST` còn trong DLQ, đã được xác định là dữ liệu kiểm thử cũ với retry count 3.

Thông điệp được giữ lại để bảo toàn minh chứng Retry/DLQ.

### 10.5. Evidence

Các dữ liệu Monitoring mới nhất được lưu tại:

`docs/evidence/week8/`

Bao gồm:
- queues.json
- metrics.json
- worker-health.json
- monitoring-report.json
- dlq-analysis.txt
- build-summary.txt
- week8-report.md

---

**Dự án đã hoàn thành các nội dung triển khai chính đến tuần 8. Các điểm cần đối chiếu về đồng bộ lịch sử và metrics được ghi nhận riêng, không che giấu sai lệch kiểm thử.**
