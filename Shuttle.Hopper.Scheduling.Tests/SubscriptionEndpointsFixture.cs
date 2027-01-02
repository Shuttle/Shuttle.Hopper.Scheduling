using System.Net;
using Asp.Versioning;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Shuttle.Access.AspNetCore;
using Shuttle.Hopper.Scheduling.RestClient;
using Shuttle.Hopper.Scheduling.WebApi;

namespace Shuttle.Hopper.Scheduling.Tests;

/// <summary>
///     Calls the endpoints over HTTP using the REST client; the permissions are only enforced by the authorization middleware, which is not used.
/// </summary>
[TestFixture]
public class SubscriptionEndpointsFixture
{
    private const string InboxWorkQueueUri = "azuresq://azure/inbox-work?a=1&b=two words+plus%2F#fragment";
    private const string MessageType = "Namespace.Outer+Message";

    private WebApplication _app = null!;
    private ISchedulingClient _client = null!;
    private ServiceProvider _clientServiceProvider = null!;
    private SubscriptionRepositoryStub _repository = null!;

    private class SubscriptionRepositoryStub : ISubscriptionRepository
    {
        public Subscription.Specification? Specification { get; private set; }
        public List<Subscription> Subscriptions { get; } = [];

        public Task AddAsync(Subscription subscription, CancellationToken cancellationToken = default)
        {
            Subscriptions.Add(subscription);

            return Task.CompletedTask;
        }

        public Task RemoveAsync(Subscription subscription, CancellationToken cancellationToken = default)
        {
            Subscriptions.RemoveAll(item => item.MessageType == subscription.MessageType && item.InboxWorkQueueUri == subscription.InboxWorkQueueUri);

            return Task.CompletedTask;
        }

        public Task<IEnumerable<Subscription>> SearchAsync(Subscription.Specification specification, CancellationToken cancellationToken = default)
        {
            Specification = specification;

            return Task.FromResult<IEnumerable<Subscription>>(Subscriptions);
        }
    }

    [SetUp]
    public async Task SetUpAsync()
    {
        _repository = new();

        var builder = WebApplication.CreateSlimBuilder();

        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddApiVersioning(options => options.ApiVersionReader = new UrlSegmentApiVersionReader());
        builder.Services.AddSingleton<ISubscriptionRepository>(_repository);

        _app = builder.Build();

        _app.MapSubscriptionEndpoints(_app.NewApiVersionSet().HasApiVersion(new ApiVersion(1, 0)).Build());

        await _app.StartAsync();

        _clientServiceProvider = new ServiceCollection()
            .AddSchedulingClient(options => options.BaseAddress = new(_app.Urls.Single()))
            .BuildServiceProvider();

        _client = _clientServiceProvider.GetRequiredService<ISchedulingClient>();
    }

    [TearDown]
    public async Task TearDownAsync()
    {
        await _clientServiceProvider.DisposeAsync();
        await _app.DisposeAsync();
    }

    [Test]
    public void Should_require_a_system_permission_for_every_endpoint()
    {
        var permissions = ((IEndpointRouteBuilder)_app).DataSources
            .SelectMany(dataSource => dataSource.Endpoints)
            .OfType<RouteEndpoint>()
            .ToDictionary(
                endpoint => $"{endpoint.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Single()} {endpoint.RoutePattern.RawText!.Replace("/v{version:apiVersion}", string.Empty)}",
                endpoint => endpoint.Metadata.GetMetadata<AccessSystemPermissionRequirement>()?.Permissions.Single());

        Assert.That(permissions, Is.EquivalentTo(new Dictionary<string, string?>
        {
            ["POST /subscriptions/search"] = "scheduling://subscriptions/view",
            ["POST /subscriptions"] = "scheduling://subscriptions/manage",
            ["DELETE /subscriptions"] = "scheduling://subscriptions/manage"
        }));
    }

    [Test]
    public async Task Should_be_able_to_register_a_subscription_async()
    {
        var response = await _client.Subscriptions.RegisterAsync(new() { MessageType = MessageType, InboxWorkQueueUri = InboxWorkQueueUri });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Content!.MessageType, Is.EqualTo(MessageType));
        Assert.That(response.Content.InboxWorkQueueUri, Is.EqualTo(InboxWorkQueueUri));
        Assert.That(_repository.Subscriptions.Single().InboxWorkQueueUri, Is.EqualTo(InboxWorkQueueUri));
    }

    [TestCase("", "queue://work")]
    [TestCase("message-type", "")]
    [TestCase("message-type", "not-a-uri")]
    public async Task Should_not_register_an_invalid_subscription_async(string messageType, string inboxWorkQueueUri)
    {
        var response = await _client.Subscriptions.RegisterAsync(new() { MessageType = messageType, InboxWorkQueueUri = inboxWorkQueueUri });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(_repository.Subscriptions, Is.Empty);
    }

    [Test]
    public async Task Should_not_register_a_subscription_that_does_not_fit_in_the_store_async()
    {
        var response = await _client.Subscriptions.RegisterAsync(new() { MessageType = new('a', 251), InboxWorkQueueUri = InboxWorkQueueUri });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(_repository.Subscriptions, Is.Empty);
    }

    [Test]
    public async Task Should_only_delete_the_given_subscription_async()
    {
        _repository.Subscriptions.Add(new(MessageType, InboxWorkQueueUri));
        _repository.Subscriptions.Add(new(MessageType, "queue://other"));

        var response = await _client.Subscriptions.DeleteAsync(MessageType, InboxWorkQueueUri);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Accepted));
        Assert.That(_repository.Subscriptions.Single().InboxWorkQueueUri, Is.EqualTo("queue://other"));
    }

    [TestCase("")]
    [TestCase("?messageType=message-type")]
    [TestCase("?messageType=message-type&inboxWorkQueueUri=")]
    public async Task Should_not_delete_without_a_message_type_and_uri_async(string query)
    {
        _repository.Subscriptions.Add(new(MessageType, InboxWorkQueueUri));

        using var httpClient = new HttpClient();

        var response = await httpClient.DeleteAsync($"{_app.Urls.Single()}/v1/subscriptions{query}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(_repository.Subscriptions, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task Should_be_able_to_search_async()
    {
        _repository.Subscriptions.Add(new(MessageType, InboxWorkQueueUri));

        var response = await _client.Subscriptions.SearchAsync(new() { MessageTypeMatch = "Message", InboxWorkQueueUriMatch = "inbox" });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(response.Content!.Single().MessageType, Is.EqualTo(MessageType));
        Assert.That(_repository.Specification!.MessageTypeMatch, Is.EqualTo("Message"));
        Assert.That(_repository.Specification.InboxWorkQueueUriMatch, Is.EqualTo("inbox"));
    }
}
