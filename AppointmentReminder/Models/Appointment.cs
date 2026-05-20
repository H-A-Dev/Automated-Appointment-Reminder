namespace AppointmentReminder.Models;

public sealed class Appointment
{
    public int Id { get; set; }
    public string PatientName { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public DateTime AppointmentDate { get; set; }
    public bool IsReminderSent { get; set; }
}
