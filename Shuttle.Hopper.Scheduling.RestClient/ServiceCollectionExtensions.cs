using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Shuttle.Contract;

namespace Shuttle.Hopper.Scheduling.RestClient;

public static class ServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddSchedulingClient(Action<SchedulingClientOptions> configureOptions)
        {
            Guard.AgainstNull(services).AddOptions<SchedulingClientOptions>().Configure(Guard.AgainstNull(configureOptions));

            services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<SchedulingClientOptions>, SchedulingClientOptionsValidator>());

            services.TryAddTransient<SchedulingHttpMessageHandler>();
            services.AddHttpClient<ISchedulingClient, SchedulingClient>("SchedulingClient", (serviceProvider, client) =>
                {
                    client.BaseAddress = serviceProvider.GetRequiredService<IOptions<SchedulingClientOptions>>().Value.BaseAddress;
                })
                .AddHttpMessageHandler<SchedulingHttpMessageHandler>();

            return services;
        }
    }
}
