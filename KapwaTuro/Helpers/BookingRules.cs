using System.Text.Json;
using KapwaTuro.Data;
using KapwaTuro.Models;
using Microsoft.EntityFrameworkCore;

namespace KapwaTuro.Helpers;

// Checks for session times. Used when booking a session and when rescheduling one.
public static class BookingRules
{
    // Returns an error message, or null if the time is ok.
    // ignoreId = the request being rescheduled, so it doesn't clash with itself (0 = new booking)
    public static async Task<string?> CheckTimeAsync(AppDbContext db, int tutorId, int studentId,
        DateTime start, int minutes, int ignoreId = 0)
    {
        if (minutes % SessionHours.LengthStep != 0)
            return $"Session length has to be in {SessionHours.LengthStep} minute steps.";

        DateTime end = start.AddMinutes(minutes);
        DateTime earliest = start.Date.AddHours(SessionHours.StartHour);
        DateTime latestEnd = start.Date.AddHours(SessionHours.EndHour);

        if (start.Second != 0 || start.Minute % SessionHours.MinuteStep != 0)
            return $"Pick a start time in {SessionHours.MinuteStep} minute steps (like 10:00 or 10:05).";
        if (start < earliest)
            return $"Sessions can start at {earliest:h:mm tt} at the earliest.";
        if (end > latestEnd)
            return $"Sessions have to end by {latestEnd:h:mm tt}. Pick an earlier time or a shorter session.";
        if (start <= DateTime.Now)
            return "That time has already passed. Pick a later time.";
        if (start.Date > DateTime.Today.AddDays(SessionHours.DaysAhead))
            return $"You can only book up to {SessionHours.DaysAhead} days ahead.";

        // get the other sessions on that day, then check if any of them overlap.
        // two sessions overlap if one starts before the other one ends.
        var sameDay = await db.BookingRequests.AsNoTracking()
            .Include(r => r.TutorService)
            .Where(r => r.Id != ignoreId
                        && r.SessionDate >= start.Date && r.SessionDate < start.Date.AddDays(1)
                        && (r.Status == RequestStatus.Pending || r.Status == RequestStatus.Accepted)
                        && (r.TutorService.TutorId == tutorId || r.StudentId == studentId))
            .ToListAsync();

        foreach (var other in sameDay)
        {
            bool overlaps = other.SessionDate < end && start < other.SessionEnd;
            if (!overlaps)
                continue;

            if (other.TutorService.TutorId == tutorId)
                return "Sorry, the tutor is already booked during part of that time. Please pick another time.";
            return "You already have another session during that time.";
        }

        return null;
    }

    // All upcoming sessions of a tutor (any of their services) so the calendar can grey them out.
    // ex. [["2026-11-22T10:15", "2026-11-22T12:15"], ...]
    public static async Task<string> GetBusyTimesJsonAsync(AppDbContext db, int tutorId, int ignoreId = 0)
    {
        var sessions = await db.BookingRequests.AsNoTracking()
            .Where(r => r.Id != ignoreId
                        && r.TutorService.TutorId == tutorId
                        && (r.Status == RequestStatus.Pending || r.Status == RequestStatus.Accepted)
                        && r.SessionDate >= DateTime.Today)
            .ToListAsync();

        var busy = new List<string[]>();
        foreach (var session in sessions)
        {
            busy.Add(new[]
            {
                session.SessionDate.ToString("yyyy-MM-ddTHH:mm"),
                session.SessionEnd.ToString("yyyy-MM-ddTHH:mm")
            });
        }
        return JsonSerializer.Serialize(busy);
    }
}
