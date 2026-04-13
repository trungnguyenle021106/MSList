using Microsoft.EntityFrameworkCore;
using MSListF.Commands.Comment.DeleteComment;
using MSListF.DBContext;

namespace MSListF.Handler.Comments;

public class DeleteCommentHandler
{
    private readonly MSListContext _db;

    public DeleteCommentHandler(MSListContext db)
    {
        _db = db;
    }

    public async Task<DeleteCommentResult> HandleAsync(DeleteCommentCommand cmd,
                                                        CancellationToken ct = default)
    {
        // 1. Load comment (AsNoTracking) để validate
        var comment = await _db.Comments
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == cmd.CommentId, ct)
            ?? throw new InvalidOperationException(
                $"Comment {cmd.CommentId} not found.");

        // 2. Load item để biết ListId — item phải còn tồn tại
        var item = await _db.ListItems
            .AsNoTracking()
            .FirstOrDefaultAsync(i => i.Id == comment.ItemId && !i.IsDeleted, ct)
            ?? throw new InvalidOperationException(
                $"Item {comment.ItemId} not found.");

        // 3. Load list để biết OwnerId — list phải còn tồn tại
        var list = await _db.Lists
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == item.ListId && !l.IsDeleted, ct)
            ?? throw new InvalidOperationException(
                $"List {item.ListId} not found.");

        // 4. Kiểm tra quyền: author | owner list | CanEditList
        await ValidateAccessAsync(item.ListId, list.OwnerId, comment.UserId, cmd.DeletedBy, ct);

        // 5. Hard delete — tracked Remove để EF cập nhật identity map
        var tracked = await _db.Comments.FindAsync(new object[] { cmd.CommentId }, ct);
        if (tracked is not null)
        {
            _db.Comments.Remove(tracked);
            await _db.SaveChangesAsync(ct);
        }

        return new DeleteCommentResult
        {
            CommentId = comment.Id,
            ItemId = comment.ItemId
        };
    }

    // ── Access check ──────────────────────────────────────────────────────────

    private async Task ValidateAccessAsync(int listId, int listOwnerId,
                                            int commentAuthorId, int userId,
                                            CancellationToken ct)
    {
        // Author của comment → được phép
        if (commentAuthorId == userId)
            return;

        // Owner của list → được phép
        if (listOwnerId == userId)
            return;

        // CanEditList còn hiệu lực → được phép
        var hasAccess = await _db.Permissions
            .AsNoTracking()
            .AnyAsync(p => p.ListId == listId
                        && p.UserId == userId
                        && p.PermissionLevel == "CanEditList"
                        && (p.ExpiresAt == null || p.ExpiresAt > DateTime.UtcNow), ct);

        if (!hasAccess)
            throw new UnauthorizedAccessException(
                $"User {userId} does not have permission to delete comment {userId} on list {listId}.");
    }
}