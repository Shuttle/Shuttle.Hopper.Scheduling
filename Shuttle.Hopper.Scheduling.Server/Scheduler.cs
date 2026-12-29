using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Shuttle.Contract;
using Shuttle.Hopper.Scheduling.Messages.v1;
using Shuttle.Reflection;

namespace Shuttle.Hopper.Scheduling.Server;

public class Scheduler(ILogger<Scheduler> logger, IServiceScopeFactory serviceScopeFactory) : BackgroundService
{
    private static readonly TimeSpan Delay = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        Guard.AgainstNull(logger);
        Guard.AgainstNull(serviceScopeFactory);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await ProcessSchedulesAsync(stoppingToken);

                await Task.Delay(Delay, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // ignore
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "{Message}", ex.AllMessages());

            Environment.Exit(1);
        }
    }

    private async Task ProcessSchedulesAsync(CancellationToken cancellationToken)
    {
        await using var scope = serviceScopeFactory.CreateAsyncScope();

        var scheduleRepository = scope.ServiceProvider.GetRequiredService<IScheduleRepository>();
        var bus = scope.ServiceProvider.GetRequiredService<IBus>();

        foreach (var schedule in await scheduleRepository.AllAsync(cancellationToken))
        {
            if (!schedule.ShouldSendNotification)
            {
                continue;
            }

            try
            {
                await NotifyAsync(bus, schedule, cancellationToken);

                schedule.SetNextNotification();

                await scheduleRepository.SetNextNotificationAsync(schedule.Id, schedule.NextNotificationAt, cancellationToken);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(ex, "[failed] : name = '{Name}' / {Message}", schedule.Name, ex.AllMessages());
            }
        }
    }

    private async Task NotifyAsync(IBus bus, Schedule schedule, CancellationToken cancellationToken)
    {
        var message = new ScheduleNotification
        {
            Name = schedule.Name,
            CronExpression = schedule.CronExpression,
            NextNotificationAt = schedule.NextNotificationAt
        };

        if (schedule.ShouldPublish)
        {
            await bus.PublishAsync(message, cancellationToken: cancellationToken);

            logger.LogDebug("[published] : name = '{Name}' / cron = '{CronExpression}' / next notification = '{NextNotificationAt:O}'", schedule.Name, schedule.CronExpression, schedule.NextNotificationAt);
        }
        else
        {
            await bus.SendAsync(message, builder => builder.WithRecipient(schedule.InboxWorkQueueUri!), cancellationToken);

            logger.LogDebug("[sent] : name = '{Name}' / cron = '{CronExpression}' / next notification = '{NextNotificationAt:O}' / inbox work queue uri = '{InboxWorkQueueUri}'", schedule.Name, schedule.CronExpression, schedule.NextNotificationAt, schedule.InboxWorkQueueUri);
        }
    }
}
