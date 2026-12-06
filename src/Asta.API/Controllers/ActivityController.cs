using AstaAPI.Domain.Activities.Contracts;
using AstaAPI.Domain.Activities.Models;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;
using System.Threading.Channels;

namespace Asta.API.Controllers;

[ApiController]
[Route("events")]
public sealed class ActivityController : ControllerBase
{
    private readonly IActivityEventService _activityEvents;
    private readonly ILogger<ActivityController> _logger;

    public ActivityController(IActivityEventService activityEvents, ILogger<ActivityController> logger)
    {
        _activityEvents = activityEvents;
        _logger = logger;
    }

    [HttpGet]
    public async Task Get(CancellationToken cancellationToken)
    {
        Response.StatusCode = StatusCodes.Status200OK;
        Response.ContentType = "text/event-stream";
        Response.Headers.CacheControl = "no-cache, no-transform";
        Response.Headers.Connection = "keep-alive";
        Response.Headers["X-Accel-Buffering"] = "no"; // evita buffer em proxy

        // Handler do Redis é síncrono; o canal desacopla do loop de escrita do SSE.
        var buffer = Channel.CreateUnbounded<ActivityEvent>(
            new UnboundedChannelOptions
            {
                SingleReader = true,
                SingleWriter = false,
            }
        );

        void OnActivity(ActivityEvent activity) => buffer.Writer.TryWrite(activity);

        try
        {
            await _activityEvents.SubscribeAsync(OnActivity);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Falha ao assinar o canal de atividades");
            buffer.Writer.TryComplete();
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            await Response.WriteAsync(": redis indisponível\n\n", cancellationToken);
            return;
        }

        _logger.LogInformation("SSE conectado");

        try
        {
            await Response.WriteAsync(": asta sse conectado\n\n", cancellationToken);
            await Response.Body.FlushAsync(cancellationToken);

            await foreach (var activity in buffer.Reader.ReadAllAsync(cancellationToken))
            {
                var payload = JsonSerializer.Serialize(
                    new
                    {
                        activity = activity.Type.ToString().ToLowerInvariant(),
                        note = activity.Note,
                        details = activity.Details.Select(detail => new
                        {
                            kind = detail.Kind,
                            value = detail.Value,
                        }),
                    }
                );

                await Response.WriteAsync($"data: {payload}\n\n", cancellationToken);
                await Response.Body.FlushAsync(cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Cliente desconectou.
        }
        finally
        {
            buffer.Writer.TryComplete();

            try
            {
                await _activityEvents.UnsubscribeAsync(OnActivity);
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "Falha ao sair do canal de atividades");
            }

            _logger.LogInformation("SSE encerrado");
        }
    }
}
