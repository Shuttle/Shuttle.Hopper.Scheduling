using Asp.Versioning;
using Asp.Versioning.Builder;
using Microsoft.AspNetCore.Mvc;
using Shuttle.Access.AspNetCore;

namespace Shuttle.Hopper.Scheduling.WebApi;

public static class SubscriptionEndpoints
{
    // The length of the columns in the Shuttle.Hopper subscription store.
    private const int MaximumLength = 250;

    public static WebApplication MapSubscriptionEndpoints(this WebApplication app, ApiVersionSet versionSet)
    {
        var apiVersion1 = new ApiVersion(1, 0);

        app.MapPost("/v{version:apiVersion}/subscriptions/search", PostSearch)
            .WithTags("Subscriptions")
            .WithApiVersionSet(versionSet)
            .MapToApiVersion(apiVersion1)
            .RequireSystemPermission(Permissions.Subscriptions.View);

        app.MapPost("/v{version:apiVersion}/subscriptions", Post)
            .WithTags("Subscriptions")
            .WithApiVersionSet(versionSet)
            .MapToApiVersion(apiVersion1)
            .RequireSystemPermission(Permissions.Subscriptions.Manage);

        // The URI identifies the subscription along with the message type, and contains slashes, so these are not part of the route.
        app.MapDelete("/v{version:apiVersion}/subscriptions", Delete)
            .WithTags("Subscriptions")
            .WithApiVersionSet(versionSet)
            .MapToApiVersion(apiVersion1)
            .RequireSystemPermission(Permissions.Subscriptions.Manage);

        return app;
    }

    private static async Task<IResult> Delete([FromQuery] string messageType, [FromQuery] string inboxWorkQueueUri, [FromServices] ISubscriptionRepository subscriptionRepository, CancellationToken cancellationToken)
    {
        // Any URI is accepted, otherwise an invalid one that is already in the store could not be removed.
        var errors = Validate(messageType, inboxWorkQueueUri);

        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        await subscriptionRepository.RemoveAsync(new(messageType, inboxWorkQueueUri), cancellationToken);

        return Results.Accepted();
    }

    private static Contracts.v1.Subscription Map(Subscription subscription)
    {
        return new()
        {
            MessageType = subscription.MessageType,
            InboxWorkQueueUri = subscription.InboxWorkQueueUri
        };
    }

    private static async Task<IResult> Post([FromBody] Contracts.v1.RegisterSubscription message, [FromServices] ISubscriptionRepository subscriptionRepository, CancellationToken cancellationToken)
    {
        var errors = Validate(message.MessageType, message.InboxWorkQueueUri);

        if (errors.Count == 0 && !Uri.TryCreate(message.InboxWorkQueueUri, UriKind.Absolute, out _))
        {
            errors.Add(nameof(message.InboxWorkQueueUri), ["An absolute URI is required."]);
        }

        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var subscription = new Subscription(message.MessageType, message.InboxWorkQueueUri);

        await subscriptionRepository.AddAsync(subscription, cancellationToken);

        return Results.Ok(Map(subscription));
    }

    private static async Task<IResult> PostSearch([FromServices] ISubscriptionRepository subscriptionRepository, [FromBody] Contracts.v1.Subscription.Specification specification, CancellationToken cancellationToken)
    {
        var search = new Subscription.Specification();

        if (!string.IsNullOrWhiteSpace(specification.MessageTypeMatch))
        {
            search.WithMessageTypeMatch(specification.MessageTypeMatch);
        }

        if (!string.IsNullOrWhiteSpace(specification.InboxWorkQueueUriMatch))
        {
            search.WithInboxWorkQueueUriMatch(specification.InboxWorkQueueUriMatch);
        }

        return Results.Ok((await subscriptionRepository.SearchAsync(search, cancellationToken)).Select(Map).ToList());
    }

    private static Dictionary<string, string[]> Validate(string messageType, string inboxWorkQueueUri)
    {
        var errors = new Dictionary<string, string[]>();

        ValidateValue(nameof(Subscription.MessageType), messageType);
        ValidateValue(nameof(Subscription.InboxWorkQueueUri), inboxWorkQueueUri);

        return errors;

        void ValidateValue(string name, string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                errors.Add(name, ["A value is required."]);
            }
            else if (value.Length > MaximumLength)
            {
                errors.Add(name, [$"The value may not be longer than {MaximumLength} characters."]);
            }
        }
    }
}
