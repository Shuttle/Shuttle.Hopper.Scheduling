using System.Net;
using System.Net.Http.Headers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NUnit.Framework;
using Shuttle.Hopper.Scheduling.RestClient;

namespace Shuttle.Hopper.Scheduling.Tests;

[TestFixture]
public class SchedulingClientFixture
{
    private class RecordingHandler : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Accepted) { RequestMessage = request });
        }
    }

    [Test]
    public async Task Should_be_able_to_configure_the_request_async()
    {
        var id = Guid.NewGuid();
        var handler = new RecordingHandler();
        var services = new ServiceCollection();

        services.AddSchedulingClient(options =>
        {
            options.BaseAddress = new("http://localhost");
            options.ConfigureHttpRequestAsync = (request, _) =>
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "token");

                return Task.CompletedTask;
            };
        });

        services.AddHttpClient("SchedulingClient").ConfigurePrimaryHttpMessageHandler(() => handler);

        await using var serviceProvider = services.BuildServiceProvider();

        await serviceProvider.GetRequiredService<ISchedulingClient>().Schedules.SetNameAsync(id, new() { Name = "new-name" });

        Assert.That(handler.Request!.Method, Is.EqualTo(HttpMethod.Patch));
        Assert.That(handler.Request.RequestUri!.AbsoluteUri, Is.EqualTo($"http://localhost/v1/schedules/{id}/name"));
        Assert.That(handler.Request.Headers.Authorization!.ToString(), Is.EqualTo("Bearer token"));
        Assert.That(handler.Request.Headers.UserAgent.ToString(), Does.StartWith("Shuttle.Hopper.Scheduling"));
    }

    [Test]
    public async Task Should_fail_when_there_is_no_base_address_async()
    {
        await using var serviceProvider = new ServiceCollection().AddSchedulingClient(_ => { }).BuildServiceProvider();

        Assert.That(() => serviceProvider.GetRequiredService<ISchedulingClient>(), Throws.TypeOf<OptionsValidationException>().With.Message.Contains("BaseAddress"));
    }
}
