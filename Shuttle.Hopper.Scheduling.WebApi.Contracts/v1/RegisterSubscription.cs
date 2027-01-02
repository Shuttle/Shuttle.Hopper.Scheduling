namespace Shuttle.Hopper.Scheduling.WebApi.Contracts.v1;

public class RegisterSubscription
{
    public string InboxWorkQueueUri { get; set; } = string.Empty;
    public string MessageType { get; set; } = string.Empty;
}
