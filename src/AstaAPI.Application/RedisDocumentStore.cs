using AstaAPI.Domain.Contracts;
using StackExchange.Redis;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AstaAPI.Application
{
    /// <summary>
    /// Documentos JSON no Redis: um valor por chave.
    /// O usuário "asta" do Redis só acessa chaves com prefixo "asta:".
    /// </summary>
    public sealed class RedisDocumentStore : IDocumentStore
    {
        private static readonly JsonSerializerOptions SerializerOptions = new(
            JsonSerializerDefaults.Web
        )
        {
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
        };

        private readonly IDatabase _database;

        public RedisDocumentStore(IConnectionMultiplexer connection)
        {
            _database = connection.GetDatabase();
        }

        public Task SaveAsync<T>(string key, T document, TimeSpan? ttl = null)
        {
            var payload = JsonSerializer.Serialize(document, SerializerOptions);

            // Expiration.Persist vira "SET ... PERSIST", que o Redis não aceita.
            // O overload com TimeSpan? manda SET puro, com EX/PX quando há TTL.
            return _database.StringSetAsync(key, payload, ttl, When.Always);
        }

        public async Task<T?> GetAsync<T>(string key)
        {
            var value = await _database.StringGetAsync(key);

            if (value.IsNullOrEmpty)
            {
                return default;
            }

            return JsonSerializer.Deserialize<T>(value.ToString(), SerializerOptions);
        }
    }
}
