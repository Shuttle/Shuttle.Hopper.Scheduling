using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using Shuttle.Contract;

namespace Shuttle.Hopper.Scheduling.SqlServer;

public class SubscriptionSqlServerOptionsValidator : IValidateOptions<SubscriptionSqlServerOptions>
{
    public ValidateOptionsResult Validate(string? name, SubscriptionSqlServerOptions options)
    {
        Guard.AgainstNull(options);

        if (string.IsNullOrWhiteSpace(options.ConnectionString))
        {
            return ValidateOptionsResult.Fail("Option 'ConnectionString' is required.");
        }

        // The schema is part of the SQL, since an identifier cannot be a parameter.
        if (!Regex.IsMatch(options.Schema ?? string.Empty, @"^[a-zA-Z_][a-zA-Z0-9_]*\z"))
        {
            return ValidateOptionsResult.Fail("Option 'Schema' is required, and has to be a valid identifier.");
        }

        return ValidateOptionsResult.Success;
    }
}
