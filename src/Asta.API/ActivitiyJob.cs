using AstaAPI.Domain.Activities.Contracts;
using AstaAPI.Domain.Activities.Models;
using AstaAPI.Domain.Contracts;

public sealed class ActivityWorker(
    IServiceScopeFactory serviceScopeFactory,
    ILogger<ActivityWorker> logger) : BackgroundService
{
    private const string RecentKey = "asta:activities:recent";
    private const string LastKey = "asta:activities:last";
    private const int RecentLimit = 20;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        TimeSpan loopTime = TimeSpan.FromSeconds(30);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = serviceScopeFactory.CreateScope();

                var activityEventService = scope.ServiceProvider
                    .GetRequiredService<IActivityEventService>();
                var documentStore = scope.ServiceProvider.GetRequiredService<IDocumentStore>();
                var brain = scope.ServiceProvider.GetRequiredService<IActivityBrain>();

                var recent = await documentStore.GetAsync<List<ActivityEvent>>(RecentKey) ?? [];
                var next = await brain.GetNextActivityAsync(recent, stoppingToken);

                recent.Add(next);

                if (recent.Count > RecentLimit)
                {
                    recent.RemoveRange(0, recent.Count - RecentLimit);
                }

                await documentStore.SaveAsync(RecentKey, recent);
                await documentStore.SaveAsync(LastKey, next, TimeSpan.FromMinutes(10));
                await activityEventService.PublishAsync(next);
                loopTime = TimeSpan.FromSeconds(next.TimeToNext);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(exception, "Falha no ciclo do cérebro do Asta");
            }

            await Task.Delay(loopTime, stoppingToken);
        }
    }
}
