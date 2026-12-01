using AstaAPI.Domain.Activities.Contracts;
using AstaAPI.Domain.Activities.Models;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;
using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AstaAPI.Application
{
    /// <summary>
    /// Pub/sub de atividades via Redis.
    /// Um único canal é assinado por processo; todos os handlers registrados
    /// (ex.: cada request SSE aberto) recebem a mesma atividade.
    /// </summary>
    public sealed class ActivityEventService : IActivityEventService
    {
        private static readonly JsonSerializerOptions SerializerOptions = new(
            JsonSerializerDefaults.Web
        )
        {
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
        };

        private readonly ISubscriber _subscriber;
        private readonly ILogger<ActivityEventService> _logger;
        private readonly RedisChannel _channel;

        private readonly ConcurrentDictionary<Action<ActivityEvent>, byte> _handlers = new();
        private readonly SemaphoreSlim _subscriptionGate = new(1, 1);

        private bool _subscribed;

        public ActivityEventService(
            IConnectionMultiplexer connection,
            string channelName,
            ILogger<ActivityEventService> logger
        )
        {
            _subscriber = connection.GetSubscriber();
            _logger = logger;
            _channel = RedisChannel.Literal(channelName);
        }

        public async Task PublishAsync(ActivityEvent activityEvent)
        {
            var payload = JsonSerializer.Serialize(activityEvent, SerializerOptions);
            await _subscriber.PublishAsync(_channel, payload);
        }

        public async Task SubscribeAsync(Action<ActivityEvent> handler)
        {
            // Falha rápido quando o Redis não está disponível: o controller devolve 503
            // em vez de deixar o SSE aberto sem eventos.
            await _subscriber.PingAsync();

            _handlers[handler] = 0;

            await _subscriptionGate.WaitAsync();

            try
            {
                if (_subscribed)
                {
                    return;
                }

                await _subscriber.SubscribeAsync(_channel, OnMessage);
                _subscribed = true;
                _logger.LogInformation("Redis: inscrito no canal {Channel}", _channel);
            }
            finally
            {
                _subscriptionGate.Release();
            }
        }

        public async Task UnsubscribeAsync(Action<ActivityEvent> handler)
        {
            _handlers.TryRemove(handler, out _);

            await _subscriptionGate.WaitAsync();

            try
            {
                if (!_handlers.IsEmpty || !_subscribed)
                {
                    return;
                }

                await _subscriber.UnsubscribeAsync(_channel);
                _subscribed = false;
                _logger.LogInformation("Redis: saiu do canal {Channel}", _channel);
            }
            finally
            {
                _subscriptionGate.Release();
            }
        }

        private void OnMessage(RedisChannel channel, RedisValue value)
        {
            ActivityEvent? activityEvent;

            try
            {
                activityEvent = JsonSerializer.Deserialize<ActivityEvent>(
                    value.ToString(),
                    SerializerOptions
                );
            }
            catch (JsonException exception)
            {
                _logger.LogWarning(exception, "Payload inválido no canal {Channel}", channel);
                return;
            }

            if (activityEvent is null)
            {
                return;
            }

            foreach (var handler in _handlers.Keys)
            {
                try
                {
                    handler(activityEvent);
                }
                catch (Exception exception)
                {
                    _logger.LogError(exception, "Handler de atividade falhou");
                }
            }
        }
    }
}
