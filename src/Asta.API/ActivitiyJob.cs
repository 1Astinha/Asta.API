using AstaAPI.Domain.Activities.Contracts;
using AstaAPI.Domain.Activities.Enums;
using AstaAPI.Domain.Activities.Models;

public sealed class ActivityWorker(
    IServiceScopeFactory serviceScopeFactory,
    ILogger<ActivityWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {

        /** TODO:
         * - Implementar o client com a LLM 
         * - Montar o payload para o a LLM 
         * - Obter a resposta da LLM e publicar no Redis
         * - Salvar o ultimo evento no redis com TTL
         * */
        var loopTimeInMinutes = TimeSpan.FromMinutes(2);

        while (!stoppingToken.IsCancellationRequested)
        {
            using var scope = serviceScopeFactory.CreateScope();

            var activityEventService = scope.ServiceProvider
                .GetRequiredService<IActivityEventService>();

            var activityEvent = new ActivityEvent
            {
                Type = ActivityType.Sleep,
                Note = "cron: ciclo de sono iniciado (10 min)"
            };

            await activityEventService.PublishAsync(activityEvent);

            await Task.Delay(loopTimeInMinutes, stoppingToken);
        }
    }
}