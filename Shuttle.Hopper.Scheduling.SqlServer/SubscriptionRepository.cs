using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using Shuttle.Contract;

namespace Shuttle.Hopper.Scheduling.SqlServer;

/// <summary>
///     Accesses the `SubscriberMessageType` table, which is created and owned by `Shuttle.Hopper.SqlServer.Subscription`.
///     A second `DbContext` in this assembly would require every `dotnet ef` command to specify the `--context`.
/// </summary>
public class SubscriptionRepository(IOptions<SubscriptionSqlServerOptions> subscriptionSqlServerOptions) : ISubscriptionRepository
{
    private const int ColumnLength = 250;

    public async Task AddAsync(Subscription subscription, CancellationToken cancellationToken = default)
    {
        Guard.AgainstNull(subscription);

        await ExecuteAsync(table => $@"
INSERT INTO {table}
(
    MessageType,
    InboxWorkQueueUri
)
SELECT
    @MessageType,
    @InboxWorkQueueUri
WHERE NOT EXISTS
(
    SELECT
        NULL
    FROM
        {table} WITH (UPDLOCK, HOLDLOCK)
    WHERE
        MessageType = @MessageType
    AND
        InboxWorkQueueUri = @InboxWorkQueueUri
)", subscription, cancellationToken);
    }

    public async Task RemoveAsync(Subscription subscription, CancellationToken cancellationToken = default)
    {
        Guard.AgainstNull(subscription);

        await ExecuteAsync(table => $@"
DELETE FROM
    {table}
WHERE
    MessageType = @MessageType
AND
    InboxWorkQueueUri = @InboxWorkQueueUri", subscription, cancellationToken);
    }

    public async Task<IEnumerable<Subscription>> SearchAsync(Subscription.Specification specification, CancellationToken cancellationToken = default)
    {
        Guard.AgainstNull(specification);

        await using var connection = new SqlConnection(subscriptionSqlServerOptions.Value.ConnectionString);
        await using var command = CreateCommand(connection, table => $@"
SELECT
    MessageType,
    InboxWorkQueueUri
FROM
    {table}
WHERE
    (@MessageTypeMatch = '' OR CHARINDEX(@MessageTypeMatch, MessageType) > 0)
AND
    (@InboxWorkQueueUriMatch = '' OR CHARINDEX(@InboxWorkQueueUriMatch, InboxWorkQueueUri) > 0)
ORDER BY
    MessageType,
    InboxWorkQueueUri");

        // The length is not limited, since a match that is truncated would return subscriptions that do not match.
        command.Parameters.Add("@MessageTypeMatch", SqlDbType.VarChar, -1).Value = specification.MessageTypeMatch;
        command.Parameters.Add("@InboxWorkQueueUriMatch", SqlDbType.VarChar, -1).Value = specification.InboxWorkQueueUriMatch;

        await connection.OpenAsync(cancellationToken);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var result = new List<Subscription>();

        while (await reader.ReadAsync(cancellationToken))
        {
            result.Add(new(reader.GetString(0), reader.GetString(1)));
        }

        return result;
    }

    private SqlCommand CreateCommand(SqlConnection connection, Func<string, string> getCommandText)
    {
        var options = subscriptionSqlServerOptions.Value;
        var command = connection.CreateCommand();

        command.CommandText = getCommandText($"[{options.Schema}].[SubscriberMessageType]");
        command.CommandTimeout = (int)options.CommandTimeout.TotalSeconds;

        return command;
    }

    private async Task ExecuteAsync(Func<string, string> getCommandText, Subscription subscription, CancellationToken cancellationToken)
    {
        // A value that is too long would otherwise be truncated by the parameter, which could affect another subscription.
        if (subscription.MessageType.Length > ColumnLength || subscription.InboxWorkQueueUri.Length > ColumnLength)
        {
            throw new ArgumentException($"The message type and inbox work queue URI may not be longer than {ColumnLength} characters.", nameof(subscription));
        }

        await using var connection = new SqlConnection(subscriptionSqlServerOptions.Value.ConnectionString);
        await using var command = CreateCommand(connection, getCommandText);

        command.Parameters.Add("@MessageType", SqlDbType.VarChar, ColumnLength).Value = subscription.MessageType;
        command.Parameters.Add("@InboxWorkQueueUri", SqlDbType.VarChar, ColumnLength).Value = subscription.InboxWorkQueueUri;

        await connection.OpenAsync(cancellationToken);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
