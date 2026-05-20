# Automated Appointment Reminder Service

A .NET 8 background service that checks for upcoming hospital appointments and places automated Arabic voice calls via **Twilio + Amazon Polly (Zeina)** exactly **48 hours** before each appointment.

Targeted for the **Armed Forces Hospital – Najran**.

---

## Architecture

```
┌─────────────────────────────────────────────┐
│  Program.cs                                 │
│  • Bootstrap DB (SQLite / SQL Server)       │
│  • Seed test data on startup                │
│  • Register ReminderWorker as HostedService │
└────────────────┬────────────────────────────┘
                 │
      ┌──────────▼──────────┐
      │   ReminderWorker    │  BackgroundService
      │  (runs every hour)  │
      └──────────┬──────────┘
                 │
     ┌───────────▼────────────┐
     │  AppointmentRepository │  SQLite / SQL Server
     │  GetUpcomingAppointments│  WHERE IsReminderSent = 0
     │  MarkReminderSent()    │    AND date in [now+47h, now+49h]
     └───────────┬────────────┘
                 │
      ┌──────────▼──────────┐
      │  TwilioCallerService │  Outbound voice call
      │  Polly.Zeina / ar-SA│  with inline TwiML
      └─────────────────────┘
```

---

## Project Structure

```
AppointmentReminder/
├── Models/
│   └── Appointment.cs                    – Domain model
├── Data/
│   └── AppointmentRepository.cs          – SQLite CRUD
├── Services/
│   └── TwilioCallerService.cs            – Twilio voice call + TwiML builder
├── Workers/
│   └── ReminderWorker.cs                 – Hourly BackgroundService loop
├── Program.cs                            – Host setup, DI wiring, startup seed
├── appsettings.json                      – Logging config (no secrets)
├── appsettings.Development.json.example  – Credential template (copy & fill in)
└── AppointmentReminder.csproj
```

---

## Database Schema

```sql
CREATE TABLE Appointments (
    Id              INTEGER PRIMARY KEY AUTOINCREMENT,
    PatientName     TEXT    NOT NULL,
    PhoneNumber     TEXT    NOT NULL,
    AppointmentDate TEXT    NOT NULL,   -- ISO-8601 UTC
    IsReminderSent  INTEGER NOT NULL DEFAULT 0
);
```

### 48-Hour Filter Query

```sql
SELECT * FROM Appointments
WHERE IsReminderSent = 0
  AND AppointmentDate BETWEEN datetime('now', '+47 hours')
                          AND datetime('now', '+49 hours');
```

---

## TwiML Voice Script (Arabic)

```xml
<?xml version="1.0" encoding="UTF-8"?>
<Response>
  <Say voice="Polly.Zeina" language="ar-SA">
    <prosody rate="93%">
      مرحباً بكِ، نود تذكيركِ بأن لديكِ موعداً قادماً بعد يومين
      في المستشفى العسكري بنجران، نتمنى لكِ موفور الصحة والعافية.
    </prosody>
  </Say>
</Response>
```

- **Voice**: `Polly.Zeina` (Amazon Polly Arabic female, via Twilio)
- **Language**: `ar-SA`
- **Rate**: `93%` for clear, unhurried articulation

---

## Configuration & Credentials

Credentials are read from `IConfiguration` — **never hardcode them in source files**.

### Option A – `appsettings.Development.json` (local dev)

```bash
cp AppointmentReminder/appsettings.Development.json.example \
   AppointmentReminder/appsettings.Development.json
# Edit appsettings.Development.json and fill in real values
```

```json
{
  "Twilio": {
    "AccountSid": "ACxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx",
    "AuthToken":  "your_auth_token",
    "FromNumber": "+12402623855",
    "TestToNumber": "+966547440076"
  }
}
```

> `appsettings.Development.json` is in `.gitignore` and will never be committed.

### Option B – Environment variables (CI / Codespaces secrets)

```bash
export Twilio__AccountSid="ACxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx"
export Twilio__AuthToken="your_auth_token"
export Twilio__FromNumber="+12402623855"
export Twilio__TestToNumber="+966547440076"
```

.NET's configuration system automatically maps `__`-separated env vars to nested JSON keys.

### Option C – GitHub Codespaces Secrets

Go to **Settings → Codespaces → Secrets** and add:

| Secret name | Value |
|---|---|
| `Twilio__AccountSid` | Your Account SID |
| `Twilio__AuthToken` | Your Auth Token |
| `Twilio__FromNumber` | Your Twilio number |
| `Twilio__TestToNumber` | Verified recipient number |

---

## Running Locally / GitHub Codespaces

### Prerequisites

- .NET 8 SDK (`dotnet --version` → `8.x`)
- Credentials configured (see above)

### Quick start (test mode)

```bash
cd AppointmentReminder
dotnet restore
dotnet run
```

On startup the service:
1. Creates `appointments.db` (SQLite).
2. **Clears** the `Appointments` table and **seeds** one record with `AppointmentDate = datetime('now', '+48 hours')`.
3. Immediately runs the first check cycle → the seeded appointment falls inside the [+47h, +49h] window → call is placed to the configured `TestToNumber`.
4. Marks `IsReminderSent = 1` to prevent duplicate calls.
5. Sleeps for 1 hour, then repeats.

### GitHub Codespaces

Open the repository in a Codespace; the `.devcontainer/devcontainer.json` pulls the official `mcr.microsoft.com/dotnet/sdk:8.0` image and runs `dotnet restore` automatically.

Set Codespace secrets for the four `Twilio__*` variables, then:

```bash
cd AppointmentReminder && dotnet run
```

---

## Production: Switch to SQL Server

Replace the `connectionString` in `Program.cs`:

```csharp
// SQLite (test)
string connectionString = $"Data Source={dbPath}";

// SQL Server (production) – read-only connection to HIS
string connectionString = builder.Configuration.GetConnectionString("SqlServer")!;
```

Update `AppointmentRepository` to use `Microsoft.Data.SqlClient` and swap `datetime('now', '+N hours')` for `DATEADD(hour, N, GETUTCDATE())`.

---

## Idempotency

Every successful Twilio call immediately sets `IsReminderSent = 1`. Even if the service restarts or the hourly cycle overlaps, the same appointment will never receive a second call.

---

## Dependencies

| Package | Version | Purpose |
|---------|---------|---------|
| `Microsoft.Extensions.Hosting` | 8.0.1 | Worker Service host |
| `Microsoft.Data.Sqlite` | 8.0.6 | Local SQLite access |
| `Twilio` | 7.2.2 | Outbound voice calls |
