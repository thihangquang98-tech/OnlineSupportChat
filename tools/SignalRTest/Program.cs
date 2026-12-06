
using Microsoft.AspNetCore.SignalR.Client;

var conversationId = Guid.Parse(
    "e500a81b-294f-470f-9a76-e994268cce34"
);

var participantId = Guid.Parse(
    "a6ac726e-df9a-4df4-851f-7529b973059c"
);

var connection = new HubConnectionBuilder()
    .WithUrl("http://localhost:5063/chatHub")
    .Build();

connection.On<Guid, Guid, string, string, DateTime>(
    "ReceiveMessage",
    (messageId, receivedConversationId, senderName, content, sentAt) =>
    {
        Console.WriteLine("\n========== RECEIVED MESSAGE ==========");
        Console.WriteLine($"Message ID: {messageId}");
        Console.WriteLine($"Conversation ID: {receivedConversationId}");
        Console.WriteLine($"Sender: {senderName}");
        Console.WriteLine($"Content: {content}");
        Console.WriteLine($"Sent At: {sentAt}");
    }
);

try
{
    Console.WriteLine("Connecting to SignalR...");

    await connection.StartAsync();

    Console.WriteLine("Connected successfully!");

    Console.WriteLine("Joining Alice's conversation...");

    await connection.InvokeAsync(
        "JoinConversation",
        conversationId,
        participantId
    );

    Console.WriteLine("Joined conversation successfully!");

    Console.WriteLine("Sending test message...");

    await connection.InvokeAsync(
        "SendMessage",
        conversationId,
        participantId,
        "Xin chao! Day la tin nhan kiem thu RabbitMQ Week 4."
    );

    await Task.Delay(1000);

    Console.WriteLine("\nTest completed.");
}
catch (Exception ex)
{
    Console.WriteLine("\nTEST FAILED:");
    Console.WriteLine(ex.ToString());
}
finally
{
    await connection.DisposeAsync();
}
