using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace KapwaTuro.Models;

// Lists used for the dropdowns
public static class Catalog
{
    public static readonly string[] Subjects =
    {
        "Mathematics", "Science", "Physics", "Chemistry", "Biology", "English", "Filipino",
        "Araling Panlipunan", "Computer Science", "Accounting", "Others"
    };

    public static readonly string[] GradeLevels =
    {
        "Junior High (7–10)", "Senior High (11–12)", "College", "Graduate"
    };

    public static readonly string[] TutoringModes = { "Online", "In-person", "Hybrid" };

    public static readonly string[] ReportReasons =
    {
        "Spam or advertising", "Rude, bullying or harassment", "Cheating (exam answers during a test)",
        "Inappropriate content", "Other"
    };
}

// When students can book sessions and how long they can be.
public static class SessionHours
{
    public const int StartHour = 8;      // sessions can start at 8:00 AM at the earliest
    public const int EndHour = 20;       // sessions have to end by 8:00 PM
    public const int MinuteStep = 5;     // start times go in 5 minute steps (10:00, 10:05, 10:10...)
    public const int MinLength = 30;     // shortest session in minutes
    public const int MaxLength = 360;    // longest session in minutes (6 hours)
    public const int LengthStep = 15;    // lengths go in 15 minute steps (30, 45, 60, 75...)
    public const int DaysAhead = 60;     // how far ahead you can book
}

// The kinds of users. Saved in the Role column of the Users table.
// Student   = normal user
// Moderator = can delete questions, answers and comments
// Admin     = can do everything a moderator can + make/remove moderators
public static class Roles
{
    public const string Student = "Student";
    public const string Moderator = "Moderator";
    public const string Admin = "Admin";
}

// How many points you get. Asking questions is free.
public static class PointRules
{
    public const int AnswerReward = 5;
    public const int HelpfulVoteReward = 1;
    public const int BestAnswerReward = 10;
}

public class User
{
    public int Id { get; set; }

    [MaxLength(20)]
    public string Username { get; set; } = "";   // used to log in and in profile links, must be unique

    [MaxLength(40)]
    public string Name { get; set; } = "";   // display name shown on the site

    public string PasswordHash { get; set; } = "";

    [MaxLength(80)]
    public string School { get; set; } = "";

    public int Points { get; set; }

    [MaxLength(20)]
    public string Role { get; set; } = Roles.Student;

    public DateTime JoinedAt { get; set; } = DateTime.Now;
}

public class Question
{
    public int Id { get; set; }

    [MaxLength(150)]
    public string Title { get; set; } = "";

    [MaxLength(5000)]
    public string Body { get; set; } = "";

    [MaxLength(50)]
    public string Subject { get; set; } = "";

    [MaxLength(50)]
    public string GradeLevel { get; set; } = "";

    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public int Views { get; set; }

    public int AuthorId { get; set; }
    public User Author { get; set; } = null!;

    public List<Answer> Answers { get; set; } = new List<Answer>();
    public List<Comment> Comments { get; set; } = new List<Comment>();

    // a question is solved when one of the answers is marked as best
    [NotMapped]
    public bool IsSolved => Answers.Any(a => a.IsBest);
}

public class Answer
{
    public int Id { get; set; }

    [MaxLength(5000)]
    public string Body { get; set; } = "";

    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public bool IsBest { get; set; }

    public int QuestionId { get; set; }
    public Question Question { get; set; } = null!;

    public int AuthorId { get; set; }
    public User Author { get; set; } = null!;

    public List<AnswerVote> Votes { get; set; } = new List<AnswerVote>();
}

// "This helped" vote. A user can only vote once per answer.
public class AnswerVote
{
    public int AnswerId { get; set; }
    public Answer Answer { get; set; } = null!;

    public int UserId { get; set; }
    public User User { get; set; } = null!;
}

// A comment on a question (AnswerId is null) or on an answer.
// If ParentId is set, it is a reply to another comment.
public class Comment
{
    public int Id { get; set; }

    [MaxLength(1000)]
    public string Body { get; set; } = "";

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public int AuthorId { get; set; }
    public User Author { get; set; } = null!;

    public int QuestionId { get; set; }
    public Question Question { get; set; } = null!;

    public int? AnswerId { get; set; }
    public Answer? Answer { get; set; }

    public int? ParentId { get; set; }
    public Comment? Parent { get; set; }
    public List<Comment> Replies { get; set; } = new List<Comment>();

    // We don't really delete comments so the replies under them still show up
    public bool IsDeleted { get; set; }
    public bool DeletedByModerator { get; set; }
}

public class TutorService
{
    public int Id { get; set; }

    [MaxLength(100)]
    public string Title { get; set; } = "";

    [MaxLength(3000)]
    public string Description { get; set; } = "";

    [MaxLength(50)]
    public string Subject { get; set; } = "";

    [Column(TypeName = "decimal(10,2)")]
    public decimal Rate { get; set; }

    [MaxLength(20)]
    public string Mode { get; set; } = "Online";

    [MaxLength(100)]
    public string Availability { get; set; } = "";

    public double Rating { get; set; }
    public int ReviewCount { get; set; }
    public int SessionsDone { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public int TutorId { get; set; }
    public User Tutor { get; set; } = null!;

    public List<BookingRequest> Requests { get; set; } = new List<BookingRequest>();
}

public enum RequestStatus
{
    Pending,
    Accepted,
    Declined
}

public class BookingRequest
{
    public int Id { get; set; }

    [MaxLength(1000)]
    public string Message { get; set; } = "";

    // the date and start time the student picked on the calendar
    public DateTime SessionDate { get; set; }

    // how long the session is in minutes (30 minutes to 6 hours)
    public int DurationMinutes { get; set; } = 60;

    [NotMapped]
    public DateTime SessionEnd => SessionDate.AddMinutes(DurationMinutes);

    // the tutor never answered and the session time already passed
    [NotMapped]
    public bool IsExpired => Status == RequestStatus.Pending && SessionDate <= DateTime.Now;

    // what we show on the site
    [NotMapped]
    public string StatusText => IsExpired ? "Expired" : Status.ToString();

    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public RequestStatus Status { get; set; } = RequestStatus.Pending;

    public int TutorServiceId { get; set; }
    public TutorService TutorService { get; set; } = null!;

    public int StudentId { get; set; }
    public User Student { get; set; } = null!;
}

// Private message between two users
public class Message
{
    public int Id { get; set; }

    [MaxLength(2000)]
    public string Body { get; set; } = "";

    public DateTime SentAt { get; set; } = DateTime.Now;
    public DateTime? ReadAt { get; set; }   // null = not read yet

    public int SenderId { get; set; }
    public User Sender { get; set; } = null!;

    public int RecipientId { get; set; }
    public User Recipient { get; set; } = null!;
}

public enum ReportStatus
{
    Open,
    Resolved,   // a moderator took action
    Dismissed   // a moderator decided it was fine
}

// A report about a question or a message. Only one of QuestionId / MessageId is set.
public class Report
{
    public int Id { get; set; }

    [MaxLength(60)]
    public string Reason { get; set; } = "";

    [MaxLength(500)]
    public string Details { get; set; } = "";

    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public ReportStatus Status { get; set; } = ReportStatus.Open;

    public int ReporterId { get; set; }
    public User Reporter { get; set; } = null!;

    public int? QuestionId { get; set; }
    public Question? Question { get; set; }

    public int? MessageId { get; set; }
    public Message? Message { get; set; }

    // "Question" or "Message". Saved so we still know what it was after it gets deleted.
    [MaxLength(10)]
    public string ItemType { get; set; } = "";

    // a copy of what was reported, so moderators can still see it if it gets deleted
    [MaxLength(150)]
    public string SavedTitle { get; set; } = "";     // question title (empty for messages)

    [MaxLength(2000)]
    public string SavedText { get; set; } = "";      // question body or message text

    [MaxLength(40)]
    public string SavedAuthor { get; set; } = "";    // who wrote it

    // true when the reported question/message is gone
    [NotMapped]
    public bool ItemDeleted => Question == null && Message == null;
}
