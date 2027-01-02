using Shuttle.Hopper.Scheduling.RestClient.v1;

namespace Shuttle.Hopper.Scheduling.RestClient;

public interface ISchedulingClient
{
    ISchedulesApi Schedules { get; }
    ISubscriptionsApi Subscriptions { get; }
}
