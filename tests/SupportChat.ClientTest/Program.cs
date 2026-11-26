
using Microsoft.AspNetCore.SignalR.Client;

Console.WriteLine("==========================================");
Console.WriteLine("       SUPPORT CHAT - CLIENT TEST");
Console.WriteLine("==========================================");

Console.Write("Nhập ConversationId: ");
var conversationInput = Console.ReadLine();

if (!Guid.TryParse(conversationInput, out var conversationId))
{
    Console.WriteLine("ConversationId không hợp lệ.");
    return;
}

Console.Write("Nhập ParticipantId đăng nhập: ");
var participantInput = Console.ReadLine();

if (!Guid.TryParse(participantInput, out var participantId))
{
    Console.WriteLine("ParticipantId không hợp lệ.");
    return;
}

// ParticipantId dùng để gửi tin nhắn.
// Enter để sử dụng ParticipantId đăng nhập.
Console.Write("Nhập ParticipantId dùng để gửi (Enter nếu giống đăng nhập): ");
var sendParticipantInput = Console.ReadLine();

var sendParticipantId = participantId;

if (!string.IsNullOrWhiteSpace(sendParticipantInput))
{
    if (!Guid.TryParse(sendParticipantInput, out sendParticipantId))
    {
        Console.WriteLine("ParticipantId gửi không hợp lệ.");
        return;
    }
}

var connection = new HubConnectionBuilder()
    .WithUrl("http://localhost:5063/chatHub")
    .WithAutomaticReconnect()
    .Build();

connection.On<Guid, string>(
    "JoinedConversation",
    (id, participantName) =>
    {
        Console.WriteLine();
        Console.WriteLine($"Đã tham gia phiên: {id}");
        Console.WriteLine($"Người tham gia: {participantName}");
    }
);

connection.On<Guid, Guid, string, string, DateTime>(
    "ReceiveMessage",
    (messageId, receivedConversationId, senderName, content, sentAt) =>
    {
        Console.WriteLine();
        Console.WriteLine($"[{sentAt.ToLocalTime():HH:mm:ss}] {senderName}: {content}");
        Console.WriteLine($"Message ID: {messageId}");
        Console.Write("Bạn: ");
    }
);

connection.Reconnected += async connectionId =>
{
    Console.WriteLine();
    Console.WriteLine("Kết nối lại thành công!");
    Console.WriteLine("Đang tham gia lại phiên hỗ trợ...");

    await connection.InvokeAsync(
        "JoinConversation",
        conversationId,
        participantId
    );

    Console.WriteLine("Đã tham gia lại phiên.");
};

try
{
    Console.WriteLine();
    Console.WriteLine("Đang kết nối đến SignalR Hub...");

    await connection.StartAsync();

    Console.WriteLine("Đã kết nối thành công!");
    Console.WriteLine($"Connection ID: {connection.ConnectionId}");

    Console.WriteLine();
    Console.WriteLine("Đang tham gia phiên hỗ trợ...");

    await connection.InvokeAsync(
        "JoinConversation",
        conversationId,
        participantId
    );

    Console.WriteLine();
    Console.WriteLine("==========================================");
    Console.WriteLine("       ĐÃ SẴN SÀNG TRÒ CHUYỆN");
    Console.WriteLine("==========================================");
    Console.WriteLine("Nhập tin nhắn để gửi.");
    Console.WriteLine("Gõ /leave để rời phiên hỗ trợ.");
    Console.WriteLine("Gõ /exit để thoát chương trình.");
    Console.WriteLine();

    while (true)
    {
        Console.Write("Bạn: ");
        var message = Console.ReadLine();

        if (string.IsNullOrWhiteSpace(message))
        {
            continue;
        }

        if (string.Equals(message, "/exit", StringComparison.OrdinalIgnoreCase))
        {
            break;
        }

        if (string.Equals(message, "/leave", StringComparison.OrdinalIgnoreCase))
        {
            await connection.InvokeAsync(
                "LeaveConversation",
                conversationId
            );

            Console.WriteLine("Đã rời khỏi phiên hỗ trợ.");
            break;
        }

        try
        {
            await connection.InvokeAsync(
                "SendMessage",
                conversationId,
                sendParticipantId,
                message
            );
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Không thể gửi tin nhắn: {ex.Message}");
        }
    }
}
catch (Exception ex)
{
    Console.WriteLine($"Lỗi kết nối hoặc tham gia phiên: {ex.Message}");
}
finally
{
    await connection.DisposeAsync();

    Console.WriteLine();
    Console.WriteLine("Đã ngắt kết nối.");
}
