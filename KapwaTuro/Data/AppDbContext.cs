using KapwaTuro.Models;
using Microsoft.EntityFrameworkCore;

namespace KapwaTuro.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<User> Users { get; set; }
    public DbSet<Question> Questions { get; set; }
    public DbSet<Answer> Answers { get; set; }
    public DbSet<AnswerVote> AnswerVotes { get; set; }
    public DbSet<Comment> Comments { get; set; }
    public DbSet<TutorService> TutorServices { get; set; }
    public DbSet<BookingRequest> BookingRequests { get; set; }
    public DbSet<Message> Messages { get; set; }
    public DbSet<Report> Reports { get; set; }
    public DbSet<Notification> Notifications { get; set; }
    public DbSet<Review> Reviews { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // no two users can have the same username
        modelBuilder.Entity<User>().HasIndex(u => u.Username).IsUnique();

        // AnswerVotes has no Id, the key is (AnswerId, UserId)
        modelBuilder.Entity<AnswerVote>().HasKey(v => new { v.AnswerId, v.UserId });

        // deleting a question also deletes its answers and comments
        modelBuilder.Entity<Answer>()
            .HasOne(a => a.Question).WithMany(q => q.Answers)
            .HasForeignKey(a => a.QuestionId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Comment>()
            .HasOne(c => c.Question).WithMany(q => q.Comments)
            .HasForeignKey(c => c.QuestionId)
            .OnDelete(DeleteBehavior.Cascade);

        // SQL Server gives an error about "multiple cascade paths" here,
        // so answer comments and replies are deleted in the code (Questions/Details)
        modelBuilder.Entity<Comment>()
            .HasOne(c => c.Answer).WithMany()
            .HasForeignKey(c => c.AnswerId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Comment>()
            .HasOne(c => c.Parent).WithMany(c => c.Replies)
            .HasForeignKey(c => c.ParentId)
            .OnDelete(DeleteBehavior.Restrict);

        // Message has two links to Users so we have to set them up by hand
        modelBuilder.Entity<Message>()
            .HasOne(m => m.Sender).WithMany()
            .HasForeignKey(m => m.SenderId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Message>()
            .HasOne(m => m.Recipient).WithMany()
            .HasForeignKey(m => m.RecipientId)
            .OnDelete(DeleteBehavior.Restrict);

        // Don't delete a user's posts when the user is deleted.
        // (this also avoids the multiple cascade paths error)
        modelBuilder.Entity<Question>().HasOne(q => q.Author).WithMany()
            .HasForeignKey(q => q.AuthorId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Answer>().HasOne(a => a.Author).WithMany()
            .HasForeignKey(a => a.AuthorId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Comment>().HasOne(c => c.Author).WithMany()
            .HasForeignKey(c => c.AuthorId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<AnswerVote>().HasOne(v => v.User).WithMany()
            .HasForeignKey(v => v.UserId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<TutorService>().HasOne(s => s.Tutor).WithMany()
            .HasForeignKey(s => s.TutorId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<BookingRequest>().HasOne(r => r.Student).WithMany()
            .HasForeignKey(r => r.StudentId).OnDelete(DeleteBehavior.Restrict);

        // when a reported question/message is deleted, keep the report (the link just becomes null)
        modelBuilder.Entity<Report>().HasOne(r => r.Question).WithMany()
            .HasForeignKey(r => r.QuestionId).OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<Report>().HasOne(r => r.Message).WithMany()
            .HasForeignKey(r => r.MessageId).OnDelete(DeleteBehavior.SetNull);
        // SetNull doesn't work here (multiple cascade paths again), so Questions/Details clears CommentId and AnswerId in the code
        modelBuilder.Entity<Report>().HasOne(r => r.Comment).WithMany()
            .HasForeignKey(r => r.CommentId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Report>().HasOne(r => r.Answer).WithMany()
            .HasForeignKey(r => r.AnswerId).OnDelete(DeleteBehavior.Restrict);
        // services are never really deleted (only hidden), so Restrict is fine
        modelBuilder.Entity<Report>().HasOne(r => r.TutorService).WithMany()
            .HasForeignKey(r => r.TutorServiceId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Report>().HasOne(r => r.Review).WithMany()
            .HasForeignKey(r => r.ReviewId).OnDelete(DeleteBehavior.SetNull);

        // one review per student per service
        modelBuilder.Entity<Review>().HasIndex(r => new { r.TutorServiceId, r.StudentId }).IsUnique();
        modelBuilder.Entity<Review>().HasOne(r => r.Student).WithMany()
            .HasForeignKey(r => r.StudentId).OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Report>().HasOne(r => r.Reporter).WithMany()
            .HasForeignKey(r => r.ReporterId).OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Notification>().HasOne(n => n.User).WithMany()
            .HasForeignKey(n => n.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}
