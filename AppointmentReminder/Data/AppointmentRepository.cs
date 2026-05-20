using AppointmentReminder.Models;
using Microsoft.Data.Sqlite;

namespace AppointmentReminder.Data;

public sealed class AppointmentRepository
{
    private readonly string _connectionString;

    public AppointmentRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public void EnsureCreated()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        const string sql = """
            CREATE TABLE IF NOT EXISTS Appointments (
                Id              INTEGER PRIMARY KEY AUTOINCREMENT,
                PatientName     TEXT    NOT NULL,
                PhoneNumber     TEXT    NOT NULL,
                AppointmentDate TEXT    NOT NULL,
                IsReminderSent  INTEGER NOT NULL DEFAULT 0
            );
            """;

        using var cmd = new SqliteCommand(sql, connection);
        cmd.ExecuteNonQuery();
    }

    public void SeedTestData(string phoneNumber)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using (var del = new SqliteCommand("DELETE FROM Appointments;", connection))
            del.ExecuteNonQuery();

        const string insert = """
            INSERT INTO Appointments (PatientName, PhoneNumber, AppointmentDate, IsReminderSent)
            VALUES ('Test Patient', @phone, datetime('now', '+48 hours'), 0);
            """;

        using var cmd = new SqliteCommand(insert, connection);
        cmd.Parameters.AddWithValue("@phone", phoneNumber);
        cmd.ExecuteNonQuery();
    }

    public IReadOnlyList<Appointment> GetUpcomingAppointments()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        // Fetch appointments that fall in the [now+47h, now+49h] window and haven't been reminded yet.
        const string sql = """
            SELECT Id, PatientName, PhoneNumber, AppointmentDate, IsReminderSent
            FROM Appointments
            WHERE IsReminderSent = 0
              AND AppointmentDate BETWEEN datetime('now', '+47 hours')
                                      AND datetime('now', '+49 hours');
            """;

        using var cmd = new SqliteCommand(sql, connection);
        using var reader = cmd.ExecuteReader();

        var results = new List<Appointment>();
        while (reader.Read())
        {
            results.Add(new Appointment
            {
                Id              = reader.GetInt32(0),
                PatientName     = reader.GetString(1),
                PhoneNumber     = reader.GetString(2),
                AppointmentDate = DateTime.Parse(reader.GetString(3)),
                IsReminderSent  = reader.GetInt32(4) == 1
            });
        }

        return results;
    }

    public void MarkReminderSent(int appointmentId)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        const string sql = "UPDATE Appointments SET IsReminderSent = 1 WHERE Id = @id;";
        using var cmd = new SqliteCommand(sql, connection);
        cmd.Parameters.AddWithValue("@id", appointmentId);
        cmd.ExecuteNonQuery();
    }
}
