namespace Shuttle.Hopper.Scheduling;

public interface ISubscriptionRepository
{
    /// <summary>
    ///     Adds the subscription; nothing happens when it already exists.
    /// </summary>
    Task AddAsync(Subscription subscription, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Removes the subscription; nothing happens when it does not exist.
    /// </summary>
    Task RemoveAsync(Subscription subscription, CancellationToken cancellationToken = default);

    Task<IEnumerable<Subscription>> SearchAsync(Subscription.Specification specification, CancellationToken cancellationToken = default);
}
