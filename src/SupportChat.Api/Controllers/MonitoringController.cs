
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SupportChat.Api.Services;
using SupportChat.Monitoring.Data;

namespace SupportChat.Api.Controllers;

[ApiController]
[Route("api/monitoring")]
public class MonitoringController : ControllerBase
{
    private const string MainQueueName =
        "supportchat.message.created";

    private const int HeartbeatTimeoutSeconds = 30;

    private readonly IRabbitMqMonitoringService _monitoringService;
    private readonly MonitoringDbContext _dbContext;
    private readonly ILogger<MonitoringController> _logger;

    public MonitoringController(
        IRabbitMqMonitoringService monitoringService,
        MonitoringDbContext dbContext,
        ILogger<MonitoringController> logger)
    {
        _monitoringService = monitoringService;
        _dbContext = dbContext;
        _logger = logger;
    }

    // GET: api/monitoring/queues
    [HttpGet("queues")]
    public async Task<IActionResult> GetQueues(
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _monitoringService.GetQueuesAsync(
                cancellationToken);

            _logger.LogInformation(
                "Queue monitoring completed. Status: {Status}, TotalQueues: {TotalQueues}",
                result.Status,
                result.TotalQueues);

            return Ok(result);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex,
                "RabbitMQ Management API request failed.");

            return StatusCode(503, new
            {
                status = "Unavailable",
                message = "RabbitMQ Management API is unavailable."
            });
        }
        catch (OperationCanceledException)
            when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(
                "RabbitMQ Management API request timed out.");

            return StatusCode(504, new
            {
                status = "Timeout",
                message = "RabbitMQ Management API request timed out."
            });
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(
                "Queue monitoring request was cancelled.");
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Unexpected error while monitoring RabbitMQ queues.");

            return StatusCode(500, new
            {
                status = "Error",
                message = "An unexpected error occurred while monitoring queues."
            });
        }
    }

    // GET: api/monitoring/metrics
    [HttpGet("metrics")]
    public async Task<IActionResult> GetMetrics(
        CancellationToken cancellationToken)
    {
        try
        {
            var metrics = await _dbContext.MetricCounters
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.Id == 1,
                    cancellationToken);

            var response = new
            {
                published = metrics?.Published ?? 0,
                processed = metrics?.Processed ?? 0,
                failed = metrics?.Failed ?? 0,
                retried = metrics?.Retried ?? 0,
                updatedAt = metrics?.UpdatedAt
            };

            _logger.LogInformation(
                "Message metrics retrieved. Published: {Published}, Processed: {Processed}, Failed: {Failed}, Retried: {Retried}",
                response.published,
                response.processed,
                response.failed,
                response.retried);

            return Ok(response);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(
                "Metrics request was cancelled.");
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Failed to retrieve message metrics.");

            return StatusCode(500, new
            {
                status = "Error",
                message = "Cannot retrieve message metrics."
            });
        }
    }

    // GET: api/monitoring/worker-health
    [HttpGet("worker-health")]
    public async Task<IActionResult> GetWorkerHealth(
        CancellationToken cancellationToken)
    {
        try
        {
            var monitoring =
                await _monitoringService.GetQueuesAsync(
                    cancellationToken);

            var mainQueue = monitoring.Queues.FirstOrDefault(
                q => q.Name == MainQueueName);

            var heartbeat = await _dbContext.WorkerHeartbeats
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.Id == 1,
                    cancellationToken);

            DateTime? lastHeartbeatAt = heartbeat == null
                ? null
                : DateTime.SpecifyKind(
                    heartbeat.LastHeartbeatAt,
                    DateTimeKind.Utc);

            double? heartbeatAgeSeconds = lastHeartbeatAt.HasValue
                ? Math.Max(
                    0,
                    (DateTime.UtcNow - lastHeartbeatAt.Value).TotalSeconds)
                : null;

            var heartbeatHealthy =
                heartbeat != null &&
                heartbeat.Status == "Running" &&
                heartbeatAgeSeconds.HasValue &&
                heartbeatAgeSeconds.Value <= HeartbeatTimeoutSeconds;

            var queueHealthy =
                mainQueue != null &&
                mainQueue.State == "running" &&
                mainQueue.Consumers > 0;

            var isHealthy = queueHealthy && heartbeatHealthy;

            var response = new
            {
                status = isHealthy ? "Healthy" : "Unhealthy",
                worker = "History.Worker",
                queue = MainQueueName,
                consumers = mainQueue?.Consumers ?? 0,
                queueState = mainQueue?.State ?? "not_found",
                heartbeatStatus = heartbeat?.Status ?? "NotFound",
                lastHeartbeatAt,
                heartbeatAgeSeconds,
                heartbeatTimeoutSeconds = HeartbeatTimeoutSeconds,
                checkedAt = DateTime.UtcNow
            };

            if (!isHealthy)
            {
                _logger.LogWarning(
                    "History Worker is unhealthy. QueueHealthy: {QueueHealthy}, HeartbeatHealthy: {HeartbeatHealthy}, HeartbeatAgeSeconds: {HeartbeatAgeSeconds}",
                    queueHealthy,
                    heartbeatHealthy,
                    heartbeatAgeSeconds);

                return StatusCode(503, response);
            }

            _logger.LogInformation(
                "History Worker is healthy. Consumers: {Consumers}, HeartbeatAgeSeconds: {HeartbeatAgeSeconds}",
                mainQueue!.Consumers,
                heartbeatAgeSeconds);

            return Ok(response);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(
                "Worker health check was cancelled.");
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Failed to check History Worker health.");

            return StatusCode(503, new
            {
                status = "Unhealthy",
                worker = "History.Worker",
                message = "Cannot verify Worker health.",
                checkedAt = DateTime.UtcNow
            });
        }
    }

    // GET: api/monitoring/report
    [HttpGet("report")]
    public async Task<IActionResult> GetReport(
        CancellationToken cancellationToken)
    {
        try
        {
            // 1. RabbitMQ queues
            var monitoring = await _monitoringService.GetQueuesAsync(
                cancellationToken);

            // 2. Message metrics
            var metrics = await _dbContext.MetricCounters
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.Id == 1,
                    cancellationToken);

            var metricsReport = new
            {
                published = metrics?.Published ?? 0,
                processed = metrics?.Processed ?? 0,
                failed = metrics?.Failed ?? 0,
                retried = metrics?.Retried ?? 0,
                updatedAt = metrics?.UpdatedAt
            };

            // 3. Worker heartbeat
            var heartbeat = await _dbContext.WorkerHeartbeats
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.Id == 1,
                    cancellationToken);

            DateTime? lastHeartbeatAt = heartbeat == null
                ? null
                : DateTime.SpecifyKind(
                    heartbeat.LastHeartbeatAt,
                    DateTimeKind.Utc);

            double? heartbeatAgeSeconds = lastHeartbeatAt.HasValue
                ? Math.Max(
                    0,
                    (DateTime.UtcNow - lastHeartbeatAt.Value).TotalSeconds)
                : null;

            var heartbeatHealthy =
                heartbeat != null &&
                heartbeat.Status == "Running" &&
                heartbeatAgeSeconds.HasValue &&
                heartbeatAgeSeconds.Value <= HeartbeatTimeoutSeconds;

            // 4. Main queue health
            var mainQueue = monitoring.Queues.FirstOrDefault(
                q => q.Name == MainQueueName);

            var queueHealthy =
                mainQueue != null &&
                mainQueue.State == "running" &&
                mainQueue.Consumers > 0;

            var workerHealthy = queueHealthy && heartbeatHealthy;

            // 5. Overall system health
            var overallHealthy =
                monitoring.Status == "Healthy" &&
                workerHealthy;

            var report = new
            {
                status = overallHealthy ? "Healthy" : "Unhealthy",
                generatedAt = DateTime.UtcNow,

                queues = new
                {
                    status = monitoring.Status,
                    totalQueues = monitoring.TotalQueues,
                    items = monitoring.Queues
                },

                metrics = metricsReport,

                workerHealth = new
                {
                    status = workerHealthy ? "Healthy" : "Unhealthy",
                    worker = "History.Worker",
                    queue = MainQueueName,
                    consumers = mainQueue?.Consumers ?? 0,
                    queueState = mainQueue?.State ?? "not_found",
                    heartbeatStatus = heartbeat?.Status ?? "NotFound",
                    lastHeartbeatAt,
                    heartbeatAgeSeconds,
                    heartbeatTimeoutSeconds = HeartbeatTimeoutSeconds
                }
            };

            _logger.LogInformation(
                "Monitoring report generated. Status: {Status}, Published: {Published}, Processed: {Processed}, WorkerHealthy: {WorkerHealthy}",
                report.status,
                metricsReport.published,
                metricsReport.processed,
                workerHealthy);

            return Ok(report);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(
                "Monitoring report request was cancelled.");
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to generate monitoring report.");

            return StatusCode(500, new
            {
                status = "Error",
                message = "Cannot generate monitoring report.",
                generatedAt = DateTime.UtcNow
            });
        }
    }
}
