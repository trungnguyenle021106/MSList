using Microsoft.EntityFrameworkCore;
using MSListF.Commands.Comment.CreateComment;
using MSListF.DBContext;
using MSListF.Entities;

namespace MSListF.Handler.Comments;

public class CreateCommentHandler
{
    private readonly MSListContext _db;

    public CreateCommentHandler(MSListContext db)
    {
        _db = db;
    }

    public async Task<CreateCommentResult?> HandleAsync(CreateCommentCommand cmd,
                                                        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Content))
            return null;

        await ValidateAsync(cmd, ct);

        var comment = new Comment
        {
            ItemId = cmd.ItemId,
            UserId = cmd.UserId,
            Content = cmd.Content.Trim(),
            CreatedAt = DateTime.UtcNow,
            IsDeleted = false
        };

        _db.Comments.Add(comment);
        await _db.SaveChangesAsync(ct);

        return new CreateCommentResult
        {
            CommentId = comment.Id,
            CreatedAt = comment.CreatedAt
        };
    }

    // ── Validate ──────────────────────────────────────────────────────────────

    private async Task ValidateAsync(CreateCommentCommand cmd, CancellationToken ct)
    {
        // Item phải tồn tại và không bị xoá
        var item = await _db.ListItems
            .AsNoTracking()
            .FirstOrDefaultAsync(i => i.Id == cmd.ItemId && !i.IsDeleted, ct)
            ?? throw new InvalidOperationException($"Item {cmd.ItemId} not found.");

        // User phải có access vào list chứa item (mọi permission level đều được)
        var list = await _db.Lists
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == item.ListId && !l.IsDeleted, ct)
            ?? throw new InvalidOperationException($"List {item.ListId} not found.");

        if (list.OwnerId == cmd.UserId)
            return;

        var hasAccess = await _db.Permissions
            .AsNoTracking()
            .AnyAsync(p => p.ListId == list.Id
                        && p.UserId == cmd.UserId
                        && (p.ExpiresAt == null || p.ExpiresAt > DateTime.UtcNow), ct);

        if (!hasAccess)
            throw new UnauthorizedAccessException(
                $"User {cmd.UserId} does not have access to comment on item {cmd.ItemId}.");
    }
}