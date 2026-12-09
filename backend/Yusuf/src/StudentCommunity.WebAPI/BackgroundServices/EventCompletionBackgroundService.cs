using Microsoft.Extensions.Options;
using StudentCommunity.Business.Options;
using StudentCommunity.Business.Services;

namespace StudentCommunity.WebAPI.BackgroundServices;

public sealed class EventCompletionBackgroundService(
    IServiceScopeFactory scopeFactory,
    IOptions<EventOptions> options,
    TimeProvider timeProvider,
    ILogger<EventCompletionBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.BackgroundCompletionEnabled)
        {
            return;
        }

        var intervalSeconds = Math.Max(1, options.Value.CompletionIntervalSeconds);
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(intervalSeconds), timeProvider);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    using var scope = scopeFactory.CreateScope();
                    var eventService = scope.ServiceProvider.GetRequiredService<IEventService>();
                    var updated = await eventService.MarkExpiredEventsCompletedAsync(stoppingToken);
                    if (updated > 0)
                    {
                        logger.LogInformation("Süresi dolan {Count} etkinlik tamamlandı olarak işaretlendi.", updated);
                    }
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Süresi dolan etkinlikler tamamlanırken hata oluştu.");
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown
        }
    }
}
