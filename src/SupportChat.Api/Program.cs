
using Microsoft.EntityFrameworkCore;
using SupportChat.Api.Data;
using SupportChat.Api.Hubs;
using SupportChat.Api.Services;
using SupportChat.Api.Settings;
using SupportChat.Monitoring.Data;
using SupportChat.Monitoring.Services;

var builder = WebApplication.CreateBuilder(args);

// ========================================
// 1. Register Controllers
// ========================================
builder.Services.AddControllers();

// ========================================
// 2. Register Chat Database
// ========================================
var chatConnectionString = builder.Configuration
    .GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "Connection string 'DefaultConnection' was not found.");

builder.Services.AddDbContext<ChatDbContext>(options =>
    options.UseSqlite(chatConnectionString));

// ========================================
// 3. Register Shared Monitoring Database
// API and History Worker use the same database
// ========================================
var projectRoot = Path.GetFullPath(
    Path.Combine(builder.Environment.ContentRootPath, "..", ".."));

var monitoringDirectory = Path.Combine(projectRoot, "data");

Directory.CreateDirectory(monitoringDirectory);

var monitoringDatabase = Path.Combine(
    monitoringDirectory,
    "monitoring.db");

var monitoringConnectionString =
    $"Data Source={monitoringDatabase}";

Console.WriteLine(
    $"Monitoring DB: {monitoringDatabase}");

builder.Services.AddDbContext<MonitoringDbContext>(options =>
    options.UseSqlite(monitoringConnectionString));

builder.Services.AddScoped<IMetricsService, MetricsService>();

// ========================================
// 4. Register RabbitMQ Settings
// ========================================
builder.Services.Configure<RabbitMqSettings>(
    builder.Configuration.GetSection(
        RabbitMqSettings.SectionName));

// Safe configuration diagnostic (never print password)
var rabbitConfig = builder.Configuration
    .GetSection(RabbitMqSettings.SectionName)
    .Get<RabbitMqSettings>();

Console.WriteLine(
    $"RabbitMQ Config: Host={rabbitConfig?.HostName}, " +
    $"Port={rabbitConfig?.Port}, " +
    $"ManagementPort={rabbitConfig?.ManagementPort}, " +
    $"UserName={rabbitConfig?.UserName}, " +
    $"PasswordConfigured={!string.IsNullOrWhiteSpace(rabbitConfig?.Password)}, " +
    $"VirtualHost={rabbitConfig?.VirtualHost}");

// ========================================
// 5. Register RabbitMQ Services
// ========================================
builder.Services.AddSingleton<
    IRabbitMqPublisher,
    RabbitMqPublisher>();

builder.Services.AddHttpClient<
    IRabbitMqMonitoringService,
    RabbitMqMonitoringService>();

// ========================================
// 6. Register Chat Service
// ========================================
builder.Services.AddScoped<
    IChatService,
    ChatService>();

// ========================================
// 7. Register SignalR
// ========================================
builder.Services.AddSignalR();

// ========================================
// 8. Register Swagger
// ========================================
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// ========================================
// 9. Build Application
// ========================================
var app = builder.Build();

// ========================================
// 10. Initialize Monitoring Database
// ========================================
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider
        .GetRequiredService<MonitoringDbContext>();

    await db.Database.EnsureCreatedAsync();
}

// ========================================
// 11. Configure HTTP Pipeline
// ========================================
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseAuthorization();

// ========================================
// 12. Map Endpoints
// ========================================
app.MapControllers();

app.MapHub<ChatHub>("/chatHub");

// ========================================
// 13. Start Application
// ========================================
app.Run();