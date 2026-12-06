using AstaAPI.Domain.Activities.Enums;

namespace AstaAPI.Domain.Activities.Models
{
    public sealed class ActivityEvent
    {
        public ActivityType Type { get; init; }
        public string Note { get; init; } = string.Empty;
        public DateTime CreatedAt { get; init; }
        public List<ActivityDetail> Details { get; init; } = [];
        public int TimeToNext { get; init; }
    }
}
