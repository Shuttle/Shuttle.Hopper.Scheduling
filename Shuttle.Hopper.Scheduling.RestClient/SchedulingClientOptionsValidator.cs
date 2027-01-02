using Microsoft.Extensions.Options;
using Shuttle.Contract;

namespace Shuttle.Hopper.Scheduling.RestClient;

public class SchedulingClientOptionsValidator : IValidateOptions<SchedulingClientOptions>
{
    public ValidateOptionsResult Validate(string? name, SchedulingClientOptions options)
    {
        return Guard.AgainstNull(options).BaseAddress == null
            ? ValidateOptionsResult.Fail("Option 'BaseAddress' must be provided.")
            : ValidateOptionsResult.Success;
    }
}
