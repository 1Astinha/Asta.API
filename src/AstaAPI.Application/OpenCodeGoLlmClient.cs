using AstaAPI.Domain.Contracts;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace AstaAPI.Application
{
    /// <summary>
    /// LLM via OpenCode Go (API OpenAI-compatible: POST {endpoint}/chat/completions).
    /// Endpoint padrão: https://opencode.ai/zen/go/v1
    /// </summary>
    public sealed class OpenCodeGoLlmClient : ILlmClient
    {
        private static readonly JsonSerializerOptions SerializerOptions = new(
            JsonSerializerDefaults.Web
        );

        private readonly HttpClient _http;
        private readonly Uri _chatCompletionsUri;
        private readonly string _model;

        public OpenCodeGoLlmClient(
            HttpClient http,
            string endpoint,
            string model,
            string apiKey
        )
        {
            _http = http;
            _model = model;

            // Uri relativo não substitui o "v1" da base se ela não terminar em "/".
            _chatCompletionsUri = new Uri(endpoint.TrimEnd('/') + "/chat/completions");

            _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                apiKey
            );

            // OpenCode usa esse header para roteamento e cache de prompt.
            _http.DefaultRequestHeaders.Add("x-opencode-session", Guid.NewGuid().ToString("N"));
        }

        public async Task<string> CompleteAsync(
            string systemPrompt,
            string userPrompt,
            CancellationToken cancellationToken = default
        )
        {
            var request = new ChatRequest
            {
                Model = _model,
                Temperature = 0.9,
                Messages =
                [
                    new ChatMessage("system", systemPrompt),
                    new ChatMessage("user", userPrompt),
                ],
            };

            using var response = await _http.PostAsJsonAsync(
                _chatCompletionsUri,
                request,
                SerializerOptions,
                cancellationToken
            );

            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var detail = body.Length > 1000 ? body[..1000] : body;
                throw new HttpRequestException(
                    $"OpenCode Go retornou {(int)response.StatusCode}: {detail}",
                    null,
                    response.StatusCode
                );
            }

            var parsed = JsonSerializer.Deserialize<ChatResponse>(body, SerializerOptions);
            var content = parsed?.Choices?.FirstOrDefault()?.Message?.Content;

            if (string.IsNullOrWhiteSpace(content))
            {
                throw new InvalidOperationException($"OpenCode Go respondeu sem conteúdo: {body}");
            }

            return content;
        }

        private sealed record ChatRequest
        {
            public required string Model { get; init; }
            public double Temperature { get; init; }
            public required ChatMessage[] Messages { get; init; }
        }

        private sealed record ChatMessage(string Role, string Content);

        private sealed record ChatResponse(ChatChoice[]? Choices);

        private sealed record ChatChoice(ChatMessage? Message);
    }
}
