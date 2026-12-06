
using Microsoft.EntityFrameworkCore;
using SupportChat.Api.Data;
using SupportChat.Api.Hubs;
using SupportChat.Api.Services;
using SupportChat.Api.Settings;

var builder = WebApplication.CreateBuilder(args);

// Register controllers
builder.Services.AddControllers();

// Register SQLite database
var connectionString = builder.Configuration
    .GetConnectionString("DefaultConnection");

builder.Services.AddDbContext<ChatDbContext>(options =>
    options.UseSqlite(connectionString));

// Register RabbitMQ settings
builder.Services.Configure<RabbitMqSettings>(
    builder.Configuration.GetSection(RabbitMqSettings.SectionName)
);

// Register Chat Service
// Register RabbitMQ Publisher
builder.Services.AddSingleton<IRabbitMqPublisher, RabbitMqPublisher>();

// Register Chat Service
builder.Services.AddScoped<IChatService, ChatService>();

// Register SignalR
builder.Services.AddSignalR();

// Register OpenAPI and Swagger
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Configure HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseAuthorization();

// Map REST API controllers
app.MapControllers();

// Map SignalR Hub
app.MapHub<ChatHub>("/chatHub");

app.Run();
