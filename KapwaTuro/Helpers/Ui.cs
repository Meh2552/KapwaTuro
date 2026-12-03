using System.Text.Encodings.Web;
using KapwaTuro.Models;
using Microsoft.AspNetCore.Html;

namespace KapwaTuro.Helpers;

/// <summary>Small display helpers used across the Razor pages.</summary>
public static class Ui
{
    private static readonly string[] AvatarPalette =
    [
        "#0f766e", "#7c3aed", "#db2777", "#ea580c", "#2563eb",
        "#059669", "#9333ea", "#0891b2", "#c2410c", "#4f46e5"
    ];

    public static string TimeAgo(DateTime time)
    {
        var d = DateTime.Now - time;
        if (d.TotalMinutes < 1) return "just now";
        if (d.TotalMinutes < 60) return $"{(int)d.TotalMinutes}m ago";
        if (d.TotalHours < 24) return $"{(int)d.TotalHours}h ago";
        if (d.TotalDays < 7) return $"{(int)d.TotalDays}d ago";
        return time.ToString("MMM d, yyyy");
    }

    public static string Initials(string name)
    {
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length switch
        {
            0 => "?",
            1 => parts[0][..1].ToUpperInvariant(),
            _ => (parts[0][..1] + parts[^1][..1]).ToUpperInvariant()
        };
    }

    /// <summary>Stable color per name (string.GetHashCode is randomized per run, so we roll our own).</summary>
    public static string AvatarColor(string name)
    {
        var hash = 0;
        foreach (var c in name) hash = (hash * 31 + c) & 0x7fffffff;
        return AvatarPalette[hash % AvatarPalette.Length];
    }

    public static IHtmlContent Avatar(string name, string size = "")
    {
        var initials = HtmlEncoder.Default.Encode(Initials(name));
        return new HtmlString(
            $"<span class=\"kt-avatar {size}\" style=\"background:{AvatarColor(name)}\" aria-hidden=\"true\">{initials}</span>");
    }

    public static string Excerpt(string text, int max)
    {
        var flat = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return flat.Length <= max ? flat : flat[..max].TrimEnd() + "…";
    }

    // 150 -> "₱150/hr", 99.5 -> "₱99.50/hr"
    public static string Rate(decimal rate)
    {
        if (rate <= 0)
            return "Free";
        if (rate % 1 == 0)
            return $"₱{rate:0}/hr";
        return $"₱{rate:0.00}/hr";
    }

    // 4 -> 4 yellow stars and 1 grey star
    public static IHtmlContent Stars(int stars)
    {
        string html = $"<span class=\"kt-review-stars\" role=\"img\" aria-label=\"{stars} out of 5 stars\">";
        for (int i = 1; i <= 5; i++)
            html += i <= stars ? "<i class=\"bi bi-star-fill\"></i>" : "<i class=\"bi bi-star\"></i>";
        return new HtmlString(html + "</span>");
    }

    // short time for small spaces: "10 AM" or "10:30 AM"
    public static string ShortTime(DateTime t)
    {
        if (t.Minute == 0)
            return t.ToString("h tt");
        return t.ToString("h:mm tt");
    }

    // 90 -> "1 hr 30 min", 45 -> "45 min", 120 -> "2 hrs"
    public static string Duration(int minutes)
    {
        int hours = minutes / 60;
        int mins = minutes % 60;
        string text = "";
        if (hours > 0)
            text = hours == 1 ? "1 hr" : hours + " hrs";
        if (mins > 0)
            text = (text + " " + mins + " min").Trim();
        return text;
    }

    // ex. "Fri, Nov 21 · 10:00 AM – 11:30 AM (1 hr 30 min)"
    public static string SessionTime(BookingRequest r)
    {
        return $"{r.SessionDate:ddd, MMM d} · {r.SessionDate:h:mm tt} – {r.SessionEnd:h:mm tt} ({Duration(r.DurationMinutes)})";
    }

    /// <summary>Community rank based on points.</summary>
    public static (string Name, string Css) Rank(int points) => points switch
    {
        >= 400 => ("Dalubhasa", "rank-4"),
        >= 250 => ("Matalino", "rank-3"),
        >= 100 => ("Masipag", "rank-2"),
        _ => ("Baguhan", "rank-1")
    };

    public static string ModeIcon(string mode) => mode switch
    {
        "Online" => "bi-camera-video",
        "In-person" => "bi-geo-alt",
        _ => "bi-shuffle"
    };
}
