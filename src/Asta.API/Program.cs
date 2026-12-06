using AstaAPI.Application;
using AstaAPI.Domain.Activities.Contracts;
using AstaAPI.Domain.Contracts;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);

// Toda a configuração sensível vem do src/Asta.API/.env (não versionado).
// Variáveis de ambiente do processo têm prioridade sobre o arquivo.
LoadDotEnv(builder);

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

const string frontCorsPolicy = "asta-front";

builder.Services.AddCors(options =>
{
    options.AddPolicy(
        frontCorsPolicy,
        policy =>
            policy
                .WithOrigins(
                    "http://localhost:4200",
                    "https://localhost:4200",
                    "http://127.0.0.1:4200",
                    "https://127.0.0.1:4200"
                )
                .AllowAnyHeader()
                .AllowAnyMethod()
    );
});

// Redis
builder.Services.AddSingleton<IConnectionMultiplexer>(_ =>
{
    // String completa (CI/secrets) tem prioridade.
    var connectionString = builder.Configuration["REDIS_CONNECTION_STRING"];

    if (string.IsNullOrWhiteSpace(connectionString))
    {
        // Host, porta, usuário e canal são configuração comum (appsettings).
        // Só a senha é credencial e vem do .env ou de variável de ambiente.
        var host = builder.Configuration["Redis:Host"] ?? "localhost";
        var port = builder.Configuration["Redis:Port"] ?? "6379";
        var user = builder.Configuration["Redis:User"] ?? "asta";
        var password = builder.Configuration["Redis:Password"];

        if (string.IsNullOrWhiteSpace(password))
        {
            password = builder.Configuration["REDIS_APP_PASSWORD"];
        }

        if (string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                "Defina REDIS_APP_PASSWORD no src/Asta.API/.env (ou Redis__Password no ambiente)."
            );
        }

        connectionString = $"{host}:{port},user={user},password={password}";
    }

    var options = ConfigurationOptions.Parse(connectionString);
    options.AbortOnConnectFail = false;

    return ConnectionMultiplexer.Connect(options);
});

builder.Services.AddSingleton<IActivityEventService>(services =>
    new ActivityEventService(
        services.GetRequiredService<IConnectionMultiplexer>(),
        builder.Configuration["Redis:ActivityChannel"] ?? "asta:activities",
        services.GetRequiredService<ILogger<ActivityEventService>>()
    )
);

builder.Services.AddSingleton<IDocumentStore>(services =>
    new RedisDocumentStore(services.GetRequiredService<IConnectionMultiplexer>())
);

// Cérebro do Asta. Trocar de LLM = trocar só a implementação de ILlmClient.
builder.Services.AddHttpClient("llm", client => client.Timeout = TimeSpan.FromSeconds(120));

builder.Services.AddSingleton<ILlmClient>(services =>
{
    var apiKey = builder.Configuration["Llm:ApiKey"];

    if (string.IsNullOrWhiteSpace(apiKey))
    {
        apiKey = builder.Configuration["OPENCODE_API_KEY"];
    }

    if (string.IsNullOrWhiteSpace(apiKey))
    {
        throw new InvalidOperationException(
            "Defina OPENCODE_API_KEY no src/Asta.API/.env (chave do OpenCode Go)."
        );
    }

    return new OpenCodeGoLlmClient(
        services.GetRequiredService<IHttpClientFactory>().CreateClient("llm"),
        builder.Configuration["Llm:Endpoint"] ?? "https://opencode.ai/zen/go/v1",
        builder.Configuration["Llm:Model"] ?? "deepseek-v4.1-flash",
        apiKey
    );
});

builder.Services.AddSingleton<IActivityBrain>(services =>
    new ActivityBrainService(services.GetRequiredService<ILlmClient>())
);


builder.Services.AddHostedService<ActivityWorker>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseCors(frontCorsPolicy);

app.UseAuthorization();

app.MapControllers();

app.Run();

/// <summary>
/// Carrega .env do content root sem sobrescrever variáveis já definidas
/// no ambiente (CI/produção manda).
/// </summary>
static void LoadDotEnv(WebApplicationBuilder builder)
{
    var path = Path.Combine(builder.Environment.ContentRootPath, ".env");

    if (!File.Exists(path))
    {
        return;
    }

    var values = new Dictionary<string, string?>();

    foreach (var rawLine in File.ReadAllLines(path))
    {
        var line = rawLine.Trim();

        if (line.Length == 0 || line.StartsWith('#'))
        {
            continue;
        }

        var separator = line.IndexOf('=');

        if (separator <= 0)
        {
            continue;
        }

        var key = line[..separator].Trim();
        var value = line[(separator + 1)..].Trim().Trim('"');

        if (builder.Configuration[key] is null)
        {
            values[key] = value;
        }
    }

    if (values.Count > 0)
    {
        builder.Configuration.AddInMemoryCollection(values);
    }
}
