using AppointmentReminder.Data;
using AppointmentReminder.Services;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AppointmentReminder.Workers;

public sealed class ReminderWorker : BackgroundService
{
    private readonly AppointmentRepository _repository;
    private readonly TwilioCallerService _caller;
    private readonly ILogger<ReminderWorker> _logger;

    private static readonly TimeSpan CheckInterval = TimeSpan.FromHours(1);

    public ReminderWorker(
        AppointmentRepository repository,
        TwilioCallerService caller,
        ILogger<ReminderWorker> logger)
    {
        _repository = repository;
        _caller     = caller;
        _logger     = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Appointment Reminder Service started. Checking every hour.");

        // Run immediately on startup, then every hour thereafter.
        while (!stoppingToken.IsCancellationRequested)
        {
            await RunCheckCycleAsync(stoppingToken);

            try
            {
                await Task.Delay(CheckInterval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        _logger.LogInformation("Appointment Reminder Service stopped.");
    }

    private async Task RunCheckCycleAsync(CancellationToken ct)
    {
        _logger.LogInformation("[{Time:HH:mm:ss}] Running appointment check cycle...", DateTime.Now);

        try
        {
            var appointments = _repository.GetUpcomingAppointments();

            if (appointments.Count == 0)
            {
                _logger.LogInformation("No appointments due for reminder in the next 47-49 hour window.");
                return;
            }

            _logger.LogInformation("Found {Count} appointment(s) to remind.", appointments.Count);

            foreach (var appointment in appointments)
            {
                if (ct.IsCancellationRequested) break;

                bool success = await _caller.PlaceReminderCallAsync(appointment);

                if (success)
                {
                    // Mark immediately to prevent re-triggering on the next hourly cycle (idempotency).
                    _repository.MarkReminderSent(appointment.Id);
                    _logger.LogInformation(
                        "Appointment {Id}: reminder sent and flagged as complete.", appointment.Id);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled error during appointment check cycle.");
        }
    }
}
