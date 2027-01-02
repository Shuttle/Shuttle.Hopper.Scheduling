using Refit;
using Shuttle.Contract;
using Shuttle.Hopper.Scheduling.RestClient.v1;

namespace Shuttle.Hopper.Scheduling.RestClient;

public class SchedulingClient(HttpClient httpClient) : ISchedulingClient
{
    public ISchedulesApi Schedules { get; } = RestService.For<ISchedulesApi>(Guard.AgainstNull(httpClient));
    public ISubscriptionsApi Subscriptions { get; } = RestService.For<ISubscriptionsApi>(Guard.AgainstNull(httpClient));
}
