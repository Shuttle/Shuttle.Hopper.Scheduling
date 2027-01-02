namespace Shuttle.Hopper.Scheduling.WebApi.Contracts.v1;

public class Subscription
{
    public string InboxWorkQueueUri { get; set; } = string.Empty;
    public string MessageType { get; set; } = string.Empty;

    public class Specification
    {
        public string InboxWorkQueueUriMatch { get; set; } = string.Empty;
        public string MessageTypeMatch { get; set; } = string.Empty;
    }
}
