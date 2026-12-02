using System.ComponentModel.DataAnnotations;

namespace KapwaTuro.Models;

// What the student fills in when booking or editing a session
public class BookingInput
{
    [Required(ErrorMessage = "Tell the tutor what you need help with.")]
    [StringLength(1000, MinimumLength = 10, ErrorMessage = "Write at least 10 characters.")]
    [Display(Name = "What do you need help with?")]
    public string Message { get; set; } = "";

    [Required(ErrorMessage = "Pick a date and time on the calendar.")]
    [Display(Name = "Pick a date and time")]
    public DateTime? SessionDate { get; set; }

    [Range(SessionHours.MinLength, SessionHours.MaxLength, ErrorMessage = "Sessions can be 30 minutes to 6 hours.")]
    [Display(Name = "How long?")]
    public int DurationMinutes { get; set; } = 60;
}

// Everything the _BookingFields partial needs (used for booking and for editing)
public class BookingFields
{
    public BookingInput Booking { get; set; } = new BookingInput();

    // the tutor's booked sessions as [start, end] pairs, as JSON for the calendar picker
    public string BusyTimesJson { get; set; } = "[]";

    public decimal Rate { get; set; }
    public string Availability { get; set; } = "";
}

// What the _SessionActions partial needs to know which buttons to show
public class SessionActions
{
    public BookingRequest Request { get; set; } = null!;
    public bool IsTutor { get; set; }
}
