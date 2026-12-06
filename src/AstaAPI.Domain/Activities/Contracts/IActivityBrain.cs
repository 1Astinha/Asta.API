using AstaAPI.Domain.Activities.Models;

namespace AstaAPI.Domain.Activities.Contracts
{
    /// <summary>
    /// Decisão da próxima atividade do Asta, com base no histórico recente.
    /// </summary>
    public interface IActivityBrain
    {
        Task<ActivityEvent> GetNextActivityAsync(
            IReadOnlyList<ActivityEvent> recentActivities,
            CancellationToken cancellationToken = default
        );
    }
}
