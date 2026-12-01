using AstaAPI.Domain.Activities.Contracts;
using AstaAPI.Domain.Activities.Models;

namespace AstaAPI.Application
{
    public sealed class ActivityEventService : IActivityEventService
    {
        public Task PublishAsync(ActivityEvent activityEvent)
        {
            throw new NotImplementedException();
        }

        public Task SubscribeAsync(Action<ActivityEvent> handler)
        {
            throw new NotImplementedException();
        }

        public Task UnsubscribeAsync(Action<ActivityEvent> handler)
        {
            throw new NotImplementedException();
        }
    }
}
