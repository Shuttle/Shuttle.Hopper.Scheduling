# Shuttle.Hopper.Scheduling.RestClient

```
PM> Install-Package Shuttle.Hopper.Scheduling.RestClient
```

Calls the `Shuttle.Hopper.Scheduling` web API via `ISchedulingClient`.

## Configuration

```c#
services.AddSchedulingClient(options =>
{
    options.BaseAddress = new Uri("__BaseAddress__");

    // or bind from configuration
    configuration
        .GetSection(SchedulingClientOptions.SectionName)
        .Bind(options);

    // optionally, configure each request, e.g. to add an authorization header
    options.ConfigureHttpRequestAsync = (request, serviceProvider) => Task.CompletedTask;
});
```

The default JSON settings structure is as follows:

```json
{
  "Shuttle": {
    "Hopper": {
      "Scheduling": {
        "Client": {
          "BaseAddress": "__BaseAddress__"
        }
      }
    }
  }
}
```

## Usage

Inject `ISchedulingClient`, which has an API for the `Schedules` and one for the `Subscriptions`:

```c#
var response = await client.Subscriptions.SearchAsync(new()
{
    MessageTypeMatch = "ScheduleNotification"
});

if (response.IsSuccessStatusCode)
{
    foreach (var subscription in response.Content!)
    {
        Console.WriteLine($"{subscription.MessageType} => {subscription.InboxWorkQueueUri}");
    }
}
```

Every method returns an `IApiResponse`, so a response that is not successful does not result in an exception unless `EnsureSuccessStatusCodeAsync()` is called.

Please take a look at the [repository](https://github.com/Shuttle/Shuttle.Hopper.Scheduling) for the endpoints and the permissions that they require.
