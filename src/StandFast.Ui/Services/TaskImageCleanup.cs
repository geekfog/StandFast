using StandFast.Application.Services;

namespace StandFast.Ui.Services;

/// <summary>
/// Removes images in task notes that no notes show any more, once at startup and then on a fixed interval, so they never pile up on lists nobody edits again.
/// Every replica runs it; removing an image another replica already removed succeeds, so they never conflict.
/// </summary>
public sealed class TaskImageCleanup(IServiceScopeFactory scopes, ILogger<TaskImageCleanup> logger) : BackgroundService
{
    /// <summary>An image becomes removable a retention period after it is added, so sweeping as often as that bounds how long an orphan lasts to twice the period.</summary>
    private static readonly TimeSpan SweepInterval = TaskService.UnlinkedImageRetention;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new(SweepInterval);

        do
        {
            await SweepAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task SweepAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using AsyncServiceScope scope = scopes.CreateAsyncScope();
            int removed = await scope.ServiceProvider.GetRequiredService<ITaskService>().RemoveUnlinkedImagesAsync(stoppingToken);
            logger.LogInformation("Removed {Count} task images no notes show.", removed);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // A failed sweep is retried at the next interval; stopping the loop would leave orphans for the life of the process.
            logger.LogWarning(exception, "Removing task images no notes show failed.");
        }
    }
}
