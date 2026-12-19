
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;

const string userSecretsId =
    "dotnet-History.Worker-8ddc1547-3789-46df-b7bb-918898236fa9";

// ============================================================
// 1. CONFIGURATION
// ============================================================

var projectDirectory = Path.Combine(
    Directory.GetCurrentDirectory(),
    "src",
    "History.DlqTool");

var builder = Host.CreateApplicationBuilder(
    new HostApplicationBuilderSettings
    {
        Args = args,
        ContentRootPath = projectDirectory
    });

var config = builder.Configuration;

// Đọc mật khẩu từ User Secrets dùng chung với History.Worker.
var secretsPath = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
    "Microsoft",
    "UserSecrets",
    userSecretsId,
    "secrets.json");

if (File.Exists(secretsPath))
{
    using var document = JsonDocument.Parse(
        await File.ReadAllTextAsync(secretsPath));

    if (document.RootElement.TryGetProperty(
        "RabbitMq:Password",
        out var passwordElement))
    {
        config["RabbitMq:Password"] = passwordElement.GetString();
    }
}

var hostName = config["RabbitMq:HostName"] ?? "localhost";

var port = int.TryParse(
    config["RabbitMq:Port"],
    out var parsedPort)
    ? parsedPort
    : 5672;

var userName = config["RabbitMq:UserName"] ?? "";
var password = config["RabbitMq:Password"] ?? "";
var virtualHost = config["RabbitMq:VirtualHost"] ?? "/";

var deadLetterQueue = config["RabbitMq:DeadLetterQueue"]
    ?? throw new InvalidOperationException(
        "Missing DeadLetterQueue configuration.");

var mainExchange = config["RabbitMq:Exchange"]
    ?? throw new InvalidOperationException(
        "Missing Exchange configuration.");

var mainRoutingKey = config["RabbitMq:RoutingKey"]
    ?? throw new InvalidOperationException(
        "Missing RoutingKey configuration.");

if (string.IsNullOrWhiteSpace(userName) ||
    string.IsNullOrWhiteSpace(password))
{
    Console.WriteLine("RabbitMQ credentials are missing.");
    Environment.ExitCode = 1;
    return;
}

// ============================================================
// 2. COMMAND
// ============================================================

var command = args.Length > 0
    ? args[0].ToLowerInvariant()
    : "status";

if (command != "status" &&
    command != "inspect" &&
    command != "replay")
{
    Console.WriteLine("Supported commands: status, inspect, replay");
    return;
}

// ============================================================
// 3. RABBITMQ CONNECTION
// ============================================================

try
{
    var factory = new ConnectionFactory
    {
        HostName = hostName,
        Port = port,
        UserName = userName,
        Password = password,
        VirtualHost = virtualHost
    };

    await using var connection =
        await factory.CreateConnectionAsync();

    // Bật Publisher Confirms và confirmation tracking.
    var channelOptions = new CreateChannelOptions(
        publisherConfirmationsEnabled: true,
        publisherConfirmationTrackingEnabled: true);

    await using var channel =
        await connection.CreateChannelAsync(channelOptions);

    // ========================================================
    // 4. STATUS - KIỂM TRA DLQ
    // ========================================================

    if (command == "status")
    {
        var queueInfo =
            await channel.QueueDeclarePassiveAsync(deadLetterQueue);

        Console.WriteLine();
        Console.WriteLine("======================================");
        Console.WriteLine("          HISTORY DLQ TOOL");
        Console.WriteLine("======================================");
        Console.WriteLine($"RabbitMQ host : {hostName}:{port}");
        Console.WriteLine($"Virtual host  : {virtualHost}");
        Console.WriteLine($"DLQ           : {deadLetterQueue}");
        Console.WriteLine("--------------------------------------");
        Console.WriteLine($"Messages      : {queueInfo.MessageCount}");
        Console.WriteLine($"Consumers     : {queueInfo.ConsumerCount}");
        Console.WriteLine("======================================");
    }

    // ========================================================
    // 5. INSPECT - XEM MESSAGE KHÔNG XÓA
    // ========================================================

    else if (command == "inspect")
    {
        var message = await channel.BasicGetAsync(
            deadLetterQueue,
            autoAck: false);

        if (message is null)
        {
            Console.WriteLine("DLQ is empty. No message to inspect.");
            return;
        }

        try
        {
            var body = Encoding.UTF8.GetString(
                message.Body.ToArray());

            Console.WriteLine();
            Console.WriteLine("======================================");
            Console.WriteLine("          DLQ MESSAGE INSPECT");
            Console.WriteLine("======================================");
            Console.WriteLine($"Exchange    : {message.Exchange}");
            Console.WriteLine($"Routing Key : {message.RoutingKey}");
            Console.WriteLine($"DeliveryTag : {message.DeliveryTag}");
            Console.WriteLine($"MessageId   : {message.BasicProperties.MessageId}");
            Console.WriteLine($"ContentType : {message.BasicProperties.ContentType}");
            Console.WriteLine("--------------------------------------");

            Console.WriteLine("HEADERS:");

            var headers = message.BasicProperties.Headers;

            if (headers is null || headers.Count == 0)
            {
                Console.WriteLine("(No headers)");
            }
            else
            {
                foreach (var header in headers)
                {
                    Console.WriteLine(
                        $"{header.Key}: {Convert.ToString(header.Value)}");
                }
            }

            Console.WriteLine("--------------------------------------");
            Console.WriteLine("MESSAGE BODY:");
            Console.WriteLine(body);
            Console.WriteLine("--------------------------------------");
        }
        finally
        {
            // Requeue message để giữ nguyên trong DLQ.
            await channel.BasicNackAsync(
                message.DeliveryTag,
                multiple: false,
                requeue: true);
        }

        Console.WriteLine("Message returned to DLQ successfully.");
        Console.WriteLine("Original message was NOT deleted.");
    }

    // ========================================================
    // 6. REPLAY - KHÔI PHỤC MESSAGE TỪ DLQ
    // ========================================================

    else if (command == "replay")
    {
        var message = await channel.BasicGetAsync(
            deadLetterQueue,
            autoAck: false);

        if (message is null)
        {
            Console.WriteLine("DLQ is empty. Nothing to replay.");
            return;
        }

        // Sao chép headers của message gốc.
        var headers = message.BasicProperties.Headers is null
            ? new Dictionary<string, object?>()
            : new Dictionary<string, object?>(
                message.BasicProperties.Headers);

        // Reset retry count.
        headers["x-retry-count"] = 0;

        // Tạo properties mới, giữ lại MessageId và thông tin cần thiết.
        var properties = new BasicProperties
        {
            ContentType = message.BasicProperties.ContentType,
            ContentEncoding = message.BasicProperties.ContentEncoding,
            Headers = headers,

            // Persistent delivery mode.
            DeliveryMode = (DeliveryModes)2,

            Priority = message.BasicProperties.Priority,
            CorrelationId = message.BasicProperties.CorrelationId,
            ReplyTo = message.BasicProperties.ReplyTo,
            Expiration = message.BasicProperties.Expiration,
            MessageId = message.BasicProperties.MessageId,
            Timestamp = message.BasicProperties.Timestamp,
            Type = message.BasicProperties.Type,
            UserId = message.BasicProperties.UserId,
            AppId = message.BasicProperties.AppId
        };

        Console.WriteLine();
        Console.WriteLine("Publishing message back to Main Exchange...");

        try
        {
            // Publish message về Main Exchange.
            // Publisher Confirms được bật trên channel.
            // mandatory = true để broker không âm thầm bỏ message
            // khi không có queue nào phù hợp với routing key.
            await channel.BasicPublishAsync(
                exchange: mainExchange,
                routingKey: mainRoutingKey,
                mandatory: true,
                basicProperties: properties,
                body: message.Body);
        }
        catch
        {
            // Chỉ NACK nếu thao tác publish thất bại.
            // Giữ message gốc trong DLQ.
            await channel.BasicNackAsync(
                message.DeliveryTag,
                multiple: false,
                requeue: true);

            throw;
        }

        // ACK message gốc sau khi publish đã được xác nhận.
        // ACK nằm ngoài catch để tránh NACK hai lần.
        await channel.BasicAckAsync(
            message.DeliveryTag,
            multiple: false);

        Console.WriteLine();
        Console.WriteLine("======================================");
        Console.WriteLine("          REPLAY SUCCESS");
        Console.WriteLine("======================================");
        Console.WriteLine($"MessageId   : {message.BasicProperties.MessageId}");
        Console.WriteLine($"Exchange    : {mainExchange}");
        Console.WriteLine($"Routing Key : {mainRoutingKey}");
        Console.WriteLine("Retry Count : 0");
        Console.WriteLine("DLQ message : ACK");
        Console.WriteLine("======================================");
    }
}
catch (Exception ex)
{
    Console.WriteLine($"DLQ Tool error: {ex.Message}");
    Environment.ExitCode = 1;
}
