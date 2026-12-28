using History.Worker;
using History.Worker.Data;
using History.Worker.Settings;
using Microsoft.EntityFrameworkCore;
using SupportChat.Monitoring.Data;
using SupportChat.Monitoring.Services;

var builder = Host.CreateApplicationBuilder(args);

// Register RabbitMQ settings
builder.Services.Configure<RabbitMqSettings>(
    builder.Configuration.GetSection(RabbitMqSettings.SectionName));

// Register History SQLite database
var connectionString = builder.Configuration
    .GetConnectionString("HistoryDatabase");

builder.Services.AddDbContext<HistoryDbContext>(options =>
    options.UseSqlite(connectionString));

// Register shared Monitoring SQLite database
var projectRoot = Path.GetFullPath(
    Path.Combine(
        AppContext.BaseDirectory,
        "..", "..", "..", "..", ".."));

var monitoringDirectory = Path.Combine(projectRoot, "data");
Directory.CreateDirectory(monitoringDirectory);

var monitoringDatabase = Path.Combine(
    monitoringDirectory,
    "monitoring.db");

var monitoringConnectionString =
    $"Data Source={monitoringDatabase}";

Console.WriteLine($"Monitoring DB: {monitoringDatabase}");

builder.Services.AddDbContext<MonitoringDbContext>(options =>
    options.UseSqlite(monitoringConnectionString));

builder.Services.AddScoped<IMetricsService, MetricsService>();
builder.Services.AddScoped<WorkerHeartbeatService>();

// Register background services
builder.Services.AddHostedService<Worker>();
builder.Services.AddHostedService<WorkerHeartbeatBackgroundService>();
var host = builder.Build();

// Ensure Monitoring database exists
using (var scope = host.Services.CreateScope())
{
    var db = scope.ServiceProvider
        .GetRequiredService<MonitoringDbContext>();

    await db.Database.EnsureCreatedAsync();
}

host.Run();
