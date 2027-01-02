using Microsoft.Extensions.Options;
using Shuttle.Contract;

namespace Shuttle.Hopper.Scheduling.RestClient;

public class SchedulingHttpMessageHandler(IOptions<SchedulingClientOptions> schedulingClientOptions, IServiceProvider serviceProvider) : DelegatingHandler
{
    private static readonly string UserAgent = GetUserAgent();

    private static string GetUserAgent()
    {
        var version = typeof(SchedulingHttpMessageHandler).Assembly.GetName().Version;

        return $"Shuttle.Hopper.Scheduling{(version != null ? $"/{version.Major}.{version.Minor}.{version.Build}" : string.Empty)}";
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Guard.AgainstNull(request);

        request.Headers.Add("User-Agent", UserAgent);

        await (schedulingClientOptions.Value.ConfigureHttpRequestAsync?.Invoke(request, serviceProvider) ?? Task.CompletedTask);

        return await base.SendAsync(request, cancellationToken);
    }
}
