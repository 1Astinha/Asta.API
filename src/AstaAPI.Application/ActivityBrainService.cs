using AstaAPI.Domain.Activities.Contracts;
using AstaAPI.Domain.Activities.Enums;
using AstaAPI.Domain.Activities.Models;
using AstaAPI.Domain.Contracts;
using System.Text.Json;

namespace AstaAPI.Application
{
    /// <summary>
    /// Cérebro do Asta: pede à LLM a próxima atividade com base no histórico recente.
    /// </summary>
    public sealed class ActivityBrainService : IActivityBrain
    {
        private const string SystemPrompt = """
            Você é o cérebro do Asta, um gato (ânimo felino) que vive no seu quarto.
            Decida o que ele faz agora, com criatividade e humor felino.
            Atividades possíveis: sleep (dormir), computer (usar o computador), eat (comer).
            Cada atividade pode ter detalhes concretos no formato {"kind":"...","value":"..."}.
            Kinds comuns: "site" (site acessado), "app", "food" (o que comeu), "place" (onde dormiu).
            Exemplos:
            - computer: [{"kind":"site","value":"reddit.com"},{"kind":"site","value":"youtube.com"}]
            - eat: [{"kind":"food","value":"ração de salmão"}]
            - sleep: [{"kind":"place","value":"na janela"}]
            Responda apenas com JSON, sem markdown:
            {"type":"<sleep|computer|eat>","note":"<frase curta em português>","details":[{"kind":"...","value":"..."}]}
            Use de 0 a 5 detalhes, curtos e específicos. Não repita os últimos sites/ações.
            """;

        private const int MaxDetails = 5;

        private static readonly JsonSerializerOptions SerializerOptions = new(
            JsonSerializerDefaults.Web
        );

        private readonly ILlmClient _llm;

        public ActivityBrainService(ILlmClient llm)
        {
            _llm = llm;
        }

        public async Task<ActivityEvent> GetNextActivityAsync(
            IReadOnlyList<ActivityEvent> recentActivities,
            CancellationToken cancellationToken = default
        )
        {
            var history =
                recentActivities.Count == 0
                    ? "(sem atividades anteriores)"
                    : string.Join(
                        "\n",
                        recentActivities.Select(activity =>
                            $"- {activity.CreatedAt:O} {activity.Type}: {activity.Note}"
                            + (
                                activity.Details.Count > 0
                                    ? $" | detalhes: {string.Join(", ", activity.Details.Select(detail => $"{detail.Kind}={detail.Value}"))}"
                                    : string.Empty
                            )
                        )
                    );

            var reply = await _llm.CompleteAsync(
                SystemPrompt,
                $"Últimas atividades (mais antiga primeiro):\n{history}\n\nQual é a próxima atividade do Asta?",
                cancellationToken
            );

            return Parse(reply);
        }

        private static ActivityEvent Parse(string reply)
        {
            BrainReply? parsed;

            try
            {
                parsed = JsonSerializer.Deserialize<BrainReply>(
                    ExtractJsonObject(reply),
                    SerializerOptions
                );
            }
            catch (JsonException exception)
            {
                throw new InvalidOperationException($"IA respondeu JSON inválido: {reply}", exception);
            }

            if (
                parsed is null
                || !Enum.TryParse<ActivityType>(parsed.Type, ignoreCase: true, out var type)
                || !Enum.IsDefined(type)
            )
            {
                throw new InvalidOperationException($"IA respondeu atividade inválida: {reply}");
            }

            return new ActivityEvent
            {
                Type = type,
                Note = parsed.Note?.Trim() ?? string.Empty,
                Details = NormalizeDetails(parsed.Details),
                CreatedAt = DateTime.UtcNow,
            };
        }

        private static List<ActivityDetail> NormalizeDetails(IEnumerable<BrainDetail?>? details)
        {
            if (details is null)
            {
                return [];
            }

            return details
                .Where(detail =>
                    !string.IsNullOrWhiteSpace(detail?.Kind)
                    && !string.IsNullOrWhiteSpace(detail.Value)
                )
                .Select(detail => new ActivityDetail(
                    detail!.Kind!.Trim().ToLowerInvariant(),
                    detail.Value!.Trim()
                ))
                .Take(MaxDetails)
                .ToList();
        }

        // Nem toda LLM respeita "sem markdown": isola o objeto JSON.
        private static string ExtractJsonObject(string reply)
        {
            var start = reply.IndexOf('{');
            var end = reply.LastIndexOf('}');

            return start >= 0 && end > start ? reply[start..(end + 1)] : reply.Trim();
        }

        private sealed record BrainReply(string? Type, string? Note, BrainDetail[]? Details);

        private sealed record BrainDetail(string? Kind, string? Value);
    }
}
