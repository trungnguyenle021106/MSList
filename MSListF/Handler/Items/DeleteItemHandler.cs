using Microsoft.EntityFrameworkCore;
using MSListF.Commands.Item.DeleteItem;
using MSListF.DBContext;

namespace MSListF.Handler.Items;

public class DeleteItemHandler
{
    private readonly MSListContext _db;

    public DeleteItemHandler(MSListContext db)
    {
        _db = db;
    }

    public async Task<DeleteItemResult> HandleAsync(DeleteItemCommand cmd,
                                                     CancellationToken ct = default)
    {
        // 1. Load item (AsNoTracking) để validate
        var item = await _db.ListItems
            .AsNoTracking()
            .FirstOrDefaultAsync(i => i.Id == cmd.ItemId, ct)
            ?? throw new InvalidOperationException(
                $"Item {cmd.ItemId} not found.");

        // 2. Phải soft delete trước mới được hard delete
        if (!item.IsDeleted)
            throw new InvalidOperationException(
                $"Item {cmd.ItemId} must be soft-deleted before it can be permanently deleted.");

        // 3. Kiểm tra list còn tồn tại
        var list = await _db.Lists
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == item.ListId && !l.IsDeleted, ct)
            ?? throw new InvalidOperationException(
                $"List {item.ListId} not found.");

        // 4. Kiểm tra quyền
        await ValidateAccessAsync(item.ListId, list.OwnerId, cmd.DeletedBy, ct);

        // 5. Xóa Comments và ItemValues trước (ListItemConfiguration dùng Cascade
        //    nhưng test seed track các entity này — cần ExecuteDeleteAsync + Clear tracker)
        await _db.Comments
            .Where(c => c.ItemId == cmd.ItemId)
            .ExecuteDeleteAsync(ct);

        await _db.ItemValues
            .Where(iv => iv.ItemId == cmd.ItemId)
            .ExecuteDeleteAsync(ct);

        // 6. Hard delete item — tracked Remove để EF cập nhật identity map
        var tracked = await _db.ListItems.FindAsync(new object[] { cmd.ItemId }, ct);
        if (tracked is not null)
        {
            _db.ListItems.Remove(tracked);
            await _db.SaveChangesAsync(ct);
        }

        return new DeleteItemResult
        {
            ItemId = item.Id,
            ListId = item.ListId
        };
    }

    // ── Access check ──────────────────────────────────────────────────────────

    private async Task ValidateAccessAsync(int listId, int listOwnerId,
                                            int userId, CancellationToken ct)
    {
        // Owner của list → luôn được phép
        if (listOwnerId == userId)
            return;

        // CanEditList hoặc CanEditItems còn hiệu lực → được phép
        var hasAccess = await _db.Permissions
            .AsNoTracking()
            .AnyAsync(p => p.ListId == listId
                        && p.UserId == userId
                        && (p.PermissionLevel == "CanEditList" ||
                            p.PermissionLevel == "CanEditItems")
                        && (p.ExpiresAt == null || p.ExpiresAt > DateTime.UtcNow), ct);

        if (!hasAccess)
            throw new UnauthorizedAccessException(
                $"User {userId} does not have permission to delete items on list {listId}.");
    }
}