using Refit;

namespace Shuttle.Hopper.Scheduling.RestClient.v1;

public interface ISchedulesApi
{
    [Delete("/v1/schedules/{id}")]
    Task<IApiResponse> DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    [Get("/v1/schedules/{id}")]
    Task<IApiResponse<WebApi.Contracts.v1.Schedule>> GetAsync(Guid id, CancellationToken cancellationToken = default);

    [Post("/v1/schedules")]
    Task<IApiResponse<WebApi.Contracts.v1.Schedule>> RegisterAsync(WebApi.Contracts.v1.RegisterSchedule message, CancellationToken cancellationToken = default);

    [Post("/v1/schedules/search")]
    Task<IApiResponse<List<WebApi.Contracts.v1.Schedule>>> SearchAsync(WebApi.Contracts.v1.Schedule.Specification specification, CancellationToken cancellationToken = default);

    [Patch("/v1/schedules/{id}/cron-expression")]
    Task<IApiResponse> SetCronExpressionAsync(Guid id, WebApi.Contracts.v1.SetCronExpression message, CancellationToken cancellationToken = default);

    [Patch("/v1/schedules/{id}/inbox-work-queue-uri")]
    Task<IApiResponse> SetInboxWorkQueueUriAsync(Guid id, WebApi.Contracts.v1.SetInboxWorkQueueUri message, CancellationToken cancellationToken = default);

    [Patch("/v1/schedules/{id}/name")]
    Task<IApiResponse> SetNameAsync(Guid id, WebApi.Contracts.v1.SetName message, CancellationToken cancellationToken = default);
}
