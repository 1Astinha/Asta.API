using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace Asta.API.Controllers;

/// <summary>
/// Stream SSE de atividades do Asta.
///
/// Contrato consumido pelo front (asta-front):
///   GET /events  ->  text/event-stream
///   data: { "activity": "sleep" | "computer" | "eat", "note": "..." }
///
/// Por enquanto a sequência é gerada em loop aqui mesmo.
/// Quando o Redis entrar, o `payload` passa a vir do pub/sub (canal de atividades)
/// e o loop vira apenas o "await" da mensagem.
/// </summary>
[ApiController]
[Route("events")]
public sealed class EventsController : ControllerBase
{
    private static readonly (string Activity, string Note)[] Script =
    [
        ("sleep", "cron: ciclo de sono iniciado (10 min)"),
        ("computer", "cron: abriu o navegador para pesquisar"),
        ("eat", "cron: horário da ração"),
        ("computer", "cron: continuou a pesquisa anterior"),
    ];

    private readonly IConfiguration _configuration;
    private readonly ILogger<EventsController> _logger;

    public EventsController(IConfiguration configuration, ILogger<EventsController> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    [HttpGet]
    public async Task Get(CancellationToken cancellationToken)
    {
        var intervalSeconds = Math.Max(1, _configuration.GetValue("Events:IntervalSeconds", 14));
        var interval = TimeSpan.FromSeconds(intervalSeconds);

        Response.StatusCode = StatusCodes.Status200OK;
        Response.ContentType = "text/event-stream";
        Response.Headers.CacheControl = "no-cache, no-transform";
        Response.Headers.Connection = "keep-alive";
        Response.Headers["X-Accel-Buffering"] = "no"; // evita buffer em proxy

        _logger.LogInformation("SSE conectado (intervalo {Interval}s)", intervalSeconds);

        var index = 0;

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var (activity, note) = Script[index % Script.Length];
                index++;

                var payload = new
                {
                    id = $"evt-{index}",
                    at = DateTimeOffset.UtcNow,
                    activity,
                    note,
                };

                await Response.WriteAsync($"id: {payload.id}\n", cancellationToken);
                await Response.WriteAsync(
                    $"data: {JsonSerializer.Serialize(payload)}\n\n",
                    cancellationToken
                );
                await Response.Body.FlushAsync(cancellationToken);

                await Task.Delay(interval, cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Cliente desconectou; nada a fazer.
        }
        finally
        {
            _logger.LogInformation("SSE encerrado após {Count} evento(s)", index);
        }
    }
}
