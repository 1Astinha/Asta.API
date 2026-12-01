# Asta API

Back-end do Asta. O front (`Asta.Client`) consome `GET /events` (SSE) e desenha as atividades.

## Redis

O `docker-compose.yml` sobe o SQL Server e o Redis (com ACL).

```bash
cd src/Asta.API
docker compose up -d redis
```

Na subida, o container gera `/tmp/users.acl` a partir das senhas do `.env`:

| Usuário | Permissões |
| --- | --- |
| `admin` | `~* &* +@all` |
| `asta` | só chaves `asta:*`, canais `asta:*`, `+@read +@write +@pubsub +@connection` |
| `default` | desabilitado |

### O que fica onde

`appsettings.json` — configuração comum, sem credencial:

```json
"Redis": { "Host": "localhost", "Port": 6379, "User": "asta", "ActivityChannel": "asta:activities" }
```

`src/Asta.API/.env` — só credencial (ignorado pelo Git):

```dotenv
DB_USER=...
DB_PASSWORD=...
SCHEMA=...
REDIS_ADMIN_PASSWORD=...
REDIS_APP_PASSWORD=...
```

`Program.cs` carrega o `.env` no boot, sem sobrescrever variáveis já definidas no ambiente. Além disso aceita:

- `REDIS_CONNECTION_STRING` — string completa, vence tudo (útil em CI).
- `Redis__Password` — senha por variável de ambiente, em vez de `REDIS_APP_PASSWORD`.

### Testar o Redis

```bash
# app: escreve e publica no canal
docker exec asta-redis redis-cli -u "redis://asta:<senha>@127.0.0.1:6379" SET asta:smoke ok
echo '{"type":"computer","note":"teste"}' | docker exec -i asta-redis \
  sh -c 'redis-cli --no-auth-warning -u "redis://asta:<senha>@127.0.0.1:6379" -x PUBLISH asta:activities'

# app: deve negar chave fora do prefixo
docker exec asta-redis redis-cli -u "redis://asta:<senha>@127.0.0.1:6379" GET outra:chave

# admin: inspeciona
docker exec asta-redis redis-cli -u "redis://admin:<senha>@127.0.0.1:6379" ACL LIST
```

### Ver o SSE

```bash
curl -N http://localhost:5027/events
# : asta sse conectado
# data: {"activity":"computer","note":"teste"}
```

## Rodar

```bash
cd src/Asta.API
dotnet run --launch-profile http   # http://localhost:5027
```

Sem Redis, `GET /events` responde `503` (o serviço faz ping antes de assinar).
