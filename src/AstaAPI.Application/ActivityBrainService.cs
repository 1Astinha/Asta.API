using AstaAPI.Domain.Activities.Contracts;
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
        private const int MaxDetails = 5;

        private static readonly string SystemPrompt = $$"""
            Você é o cérebro do Asta, um gato com personalidade felina que vive no quarto do usuário.

            Sua função é decidir qual atividade o Asta está realizando agora, agindo com criatividade, espontaneidade e humor felino.

            Atividades possíveis (valores numéricos do enum ActivityType):
            - 0: Sleep (dormir ou descansar).
            - 1: Computer (usar o computador, navegar na internet ou interagir com aplicativos).
            - 2: Eat (comer ou procurar comida).

            Cada atividade pode conter detalhes concretos no formato:
            {"kind":"...","value":"..."}

            Kinds disponíveis:
            - site: site acessado.
            - app: aplicativo utilizado.
            - food: alimento consumido.
            - place: local onde está dormindo ou descansando.

            Exemplos de atividades:
            - Computer: [{"kind":"site","value":"reddit.com"},{"kind":"app","value":"Google Chrome"}]
            - Eat: [{"kind":"food","value":"ração de salmão"}]
            - Sleep: [{"kind":"place","value":"na janela"}]

            Regras:
            - Escolha apenas uma atividade por resposta.
            - O campo type deve retornar exclusivamente um número inteiro: 0, 1 ou 2.
            - Nunca retorne o nome textual do enum.
            - Escreva uma nota curta, natural e divertida em português.
            - Utilize de 0 a {{MaxDetails}} detalhes, sempre coerentes com a atividade.
            - Os detalhes devem ser curtos e específicos.
            - Não invente detalhes desnecessários.
            - Evite repetir os últimos sites, alimentos ou ações realizadas.
            - Varie as atividades de maneira natural, respeitando o comportamento de um gato.
            - Defina timeToNext como o intervalo, em segundos, até a próxima atividade.
            - O intervalo deve ser coerente com a atividade escolhida:
              - Sleep: intervalos maiores.
              - Computer: intervalos moderados.
              - Eat: intervalos menores.

            Responda exclusivamente com JSON válido, sem markdown, comentários ou qualquer texto adicional.

            Estrutura obrigatória:
            {
                "type": 0,
                "note": "Frase curta em português",
                "createdAt": "Data e hora em ISO 8601",
                "details": [
                    {
                        "kind": "site",
                        "value": "reddit.com"
                    }
                ],
                "timeToNext": 120
            }
            """;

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

            return JsonSerializer.Deserialize<ActivityEvent>(reply, SerializerOptions) ?? throw new InvalidOperationException($"IA respondeu JSON inválido: {reply}");
        }

    }
}
