namespace Shuttle.Hopper.Scheduling.RestClient;

public class SchedulingClientOptions
{
    public const string SectionName = "Shuttle:Hopper:Scheduling:Client";

    public Uri? BaseAddress { get; set; }
    public Func<HttpRequestMessage, IServiceProvider, Task>? ConfigureHttpRequestAsync { get; set; }
}
