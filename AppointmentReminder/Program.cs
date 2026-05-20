using AppointmentReminder.Data;
using AppointmentReminder.Services;
using AppointmentReminder.Workers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

var builder = Host.CreateApplicationBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddConsole();

// ── Twilio credentials (set via environment variables or appsettings) ──────
string accountSid   = builder.Configuration["Twilio:AccountSid"]
                          ?.Trim().NullIfEmpty()
                      ?? throw new InvalidOperationException("Twilio:AccountSid is not configured.");
string authToken    = builder.Configuration["Twilio:AuthToken"]
                          ?.Trim().NullIfEmpty()
                      ?? throw new InvalidOperationException("Twilio:AuthToken is not configured.");
string fromNumber   = builder.Configuration["Twilio:FromNumber"]
                          ?.Trim().NullIfEmpty()
                      ?? throw new InvalidOperationException("Twilio:FromNumber is not configured.");
string testToNumber = builder.Configuration["Twilio:TestToNumber"]
                          ?.Trim().NullIfEmpty()
                      ?? throw new InvalidOperationException("Twilio:TestToNumber is not configured.");
// ──────────────────────────────────────────────────────────────────────────

// SQLite connection – file lives next to the executable.
string dbPath         = Path.Combine(AppContext.BaseDirectory, "appointments.db");
string connectionString = $"Data Source={dbPath}";

// Bootstrap database & seed test data.
var repo = new AppointmentRepository(connectionString);
repo.EnsureCreated();
repo.SeedTestData(testToNumber);

using var loggerFactory = LoggerFactory.Create(b => b.AddConsole());
var callerLogger = loggerFactory.CreateLogger<TwilioCallerService>();
var caller = new TwilioCallerService(accountSid, authToken, fromNumber, callerLogger);

builder.Services.AddSingleton(repo);
builder.Services.AddSingleton(caller);
builder.Services.AddHostedService<ReminderWorker>();

var host = builder.Build();
await host.RunAsync();

static class StringExtensions
{
    public static string? NullIfEmpty(this string s) => s.Length == 0 ? null : s;
}
