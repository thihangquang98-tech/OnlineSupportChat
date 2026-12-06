using History.Worker;
using History.Worker.Data;
using History.Worker.Settings;
using Microsoft.EntityFrameworkCore;

var builder = Host.CreateApplicationBuilder(args);

// Register RabbitMQ settings
builder.Services.Configure<RabbitMqSettings>(
    builder.Configuration.GetSection(RabbitMqSettings.SectionName));

// Register History SQLite database
var connectionString = builder.Configuration
    .GetConnectionString("HistoryDatabase");

builder.Services.AddDbContext<HistoryDbContext>(options =>
    options.UseSqlite(connectionString));

// Register background worker
builder.Services.AddHostedService<Worker>();

var host = builder.Build();
host.Run();
