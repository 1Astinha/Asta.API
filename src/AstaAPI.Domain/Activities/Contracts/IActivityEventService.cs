using AstaAPI.Domain.Activities.Models;

namespace AstaAPI.Domain.Activities.Contracts
{
    public interface IActivityEventService
    {
        Task SubscribeAsync(Action<ActivityEvent> handler);
        Task PublishAsync(ActivityEvent activityEvent);
        Task UnsubscribeAsync(Action<ActivityEvent> handler);
    }
}
