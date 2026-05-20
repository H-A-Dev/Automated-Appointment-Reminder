using AppointmentReminder.Models;
using Microsoft.Extensions.Logging;
using Twilio;
using Twilio.Rest.Api.V2010.Account;
using Twilio.Types;

namespace AppointmentReminder.Services;

public sealed class TwilioCallerService
{
    private readonly string _fromNumber;
    private readonly ILogger<TwilioCallerService> _logger;

    // Arabic reminder script (Armed Forces Hospital – Najran)
    private const string ReminderText =
        "مرحباً بكِ، نود تذكيركِ بأن لديكِ موعداً قادماً بعد يومين في المستشفى العسكري بنجران، نتمنى لكِ موفور الصحة والعافية.";

    public TwilioCallerService(
        string accountSid,
        string authToken,
        string fromNumber,
        ILogger<TwilioCallerService> logger)
    {
        _fromNumber = fromNumber;
        _logger = logger;

        TwilioClient.Init(accountSid, authToken);
    }

    public async Task<bool> PlaceReminderCallAsync(Appointment appointment)
    {
        try
        {
            // Build inline TwiML with Amazon Polly (Zeina – Arabic SA) at a slightly reduced rate.
            string twiml = BuildTwiml(ReminderText);

            var call = await CallResource.CreateAsync(
                to:    new PhoneNumber(appointment.PhoneNumber),
                from:  new PhoneNumber(_fromNumber),
                twiml: new Twilio.Types.Twiml(twiml));

            _logger.LogInformation(
                "Call initiated for appointment {Id} (patient: {Name}, to: {Phone}). Twilio SID: {CallSid}",
                appointment.Id, appointment.PatientName, appointment.PhoneNumber, call.Sid);

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Failed to place call for appointment {Id} (to: {Phone})",
                appointment.Id, appointment.PhoneNumber);
            return false;
        }
    }

    private static string BuildTwiml(string text)
    {
        // Escaping is minimal – the text contains no XML-special characters.
        return $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <Response>
              <Say voice="Polly.Zeina" language="ar-SA">
                <prosody rate="93%">{text}</prosody>
              </Say>
            </Response>
            """;
    }
}
