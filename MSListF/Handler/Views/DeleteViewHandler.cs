using Microsoft.EntityFrameworkCore;
using MSListF.Commands.View.DeleteView;
using MSListF.DBContext;

namespace MSListF.Handler.Views;

public class DeleteViewHandler
{
    private readonly MSListContext _db;

    public DeleteViewHandler(MSListContext db)
    {
        _db = db;
    }

    public async Task<DeleteViewResult> HandleAsync(DeleteViewCommand cmd,
                                                     CancellationToken ct = default)
    {
        // 1. Lấy view — phải tồn tại
        var view = await _db.Views
            .AsNoTracking()
            .FirstOrDefaultAsync(v => v.Id == cmd.ViewId, ct)
            ?? throw new InvalidOperationException(
                $"View {cmd.ViewId} not found.");

        // 2. Không cho xóa view default
        if (view.IsDefault)
            throw new InvalidOperationException(
                $"View {cmd.ViewId} is the default view and cannot be deleted.");

        // 3. Kiểm tra quyền: owner list | CanEditList | owner của view
        await ValidateAccessAsync(view.ListId, view.OwnerId, cmd.DeletedBy, ct);

        // 4. Hard delete
        await _db.Views
            .Where(v => v.Id == cmd.ViewId)
            .ExecuteDeleteAsync(ct);

        return new DeleteViewResult
        {
            ViewId = view.Id,
            ListId = view.ListId
        };
    }

    // ── Access check ──────────────────────────────────────────────────────────

    private async Task ValidateAccessAsync(int listId, int viewOwnerId,
                                            int userId, CancellationToken ct)
    {
        // Lấy list để biết OwnerId
        var list = await _db.Lists
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == listId && !l.IsDeleted, ct)
            ?? throw new InvalidOperationException(
                $"List {listId} not found.");

        // Owner của list → luôn được phép
        if (list.OwnerId == userId)
            return;

        // Owner của view đó → được phép (dù chỉ CanView)
        if (viewOwnerId == userId)
            return;

        // Có permission CanEditList còn hiệu lực → được phép
        var hasEditListPermission = await _db.Permissions
            .AsNoTracking()
            .AnyAsync(p => p.ListId == listId
                        && p.UserId == userId
                        && p.PermissionLevel == "CanEditList"
                        && (p.ExpiresAt == null || p.ExpiresAt > DateTime.UtcNow), ct);

        if (hasEditListPermission)
            return;

        throw new UnauthorizedAccessException(
            $"User {userId} does not have permission to delete view on list {listId}.");
    }
}