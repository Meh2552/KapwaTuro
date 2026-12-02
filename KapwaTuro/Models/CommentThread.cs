namespace KapwaTuro.Models;

/// <summary>Everything the comment partials need to draw nested threads for one question page.</summary>
public class CommentContext
{
    private readonly ILookup<int, Comment> _replies;
    private readonly Dictionary<int, bool> _visible = [];

    public CommentContext(int questionId, IEnumerable<Comment> allComments, int? currentUserId, bool isModerator)
    {
        QuestionId = questionId;
        All = allComments.ToList();
        CurrentUserId = currentUserId;
        IsModerator = isModerator;
        _replies = All.Where(c => c.ParentId != null).ToLookup(c => c.ParentId!.Value);
    }

    public int QuestionId { get; }
    public List<Comment> All { get; }
    public int? CurrentUserId { get; }
    public bool IsModerator { get; }
    public bool CanComment => CurrentUserId != null;

    /// <summary>Top-level comments on the question (answerId null) or on an answer.</summary>
    public List<Comment> Roots(int? answerId) =>
        All.Where(c => c.ParentId == null && c.AnswerId == answerId && IsVisible(c))
           .OrderBy(c => c.CreatedAt).ToList();

    public List<Comment> RepliesTo(Comment c) =>
        _replies[c.Id].Where(IsVisible).OrderBy(r => r.CreatedAt).ToList();

    public int CountFor(int? answerId) =>
        All.Count(c => c.AnswerId == answerId && !c.IsDeleted);

    public bool CanDelete(Comment c) => !c.IsDeleted && (IsModerator || c.AuthorId == CurrentUserId);

    /// <summary>A deleted comment is still shown (as a placeholder) if it has visible replies.</summary>
    public bool IsVisible(Comment c)
    {
        if (_visible.TryGetValue(c.Id, out var v)) return v;
        v = !c.IsDeleted || _replies[c.Id].Any(IsVisible);
        _visible[c.Id] = v;
        return v;
    }
}

public record CommentNode(Comment Comment, CommentContext Context, int Depth);

public record CommentSection(CommentContext Context, int? AnswerId);
