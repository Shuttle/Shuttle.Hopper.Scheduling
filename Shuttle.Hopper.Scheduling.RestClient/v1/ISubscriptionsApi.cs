using Refit;

namespace Shuttle.Hopper.Scheduling.RestClient.v1;

public interface ISubscriptionsApi
{
    [Delete("/v1/subscriptions")]
    Task<IApiResponse> DeleteAsync([Query] string messageType, [Query] string inboxWorkQueueUri, CancellationToken cancellationToken = default);

    [Post("/v1/subscriptions")]
    Task<IApiResponse<WebApi.Contracts.v1.Subscription>> RegisterAsync(WebApi.Contracts.v1.RegisterSubscription message, CancellationToken cancellationToken = default);

    [Post("/v1/subscriptions/search")]
    Task<IApiResponse<List<WebApi.Contracts.v1.Subscription>>> SearchAsync(WebApi.Contracts.v1.Subscription.Specification specification, CancellationToken cancellationToken = default);
}
