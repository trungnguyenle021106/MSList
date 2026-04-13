using Microsoft.EntityFrameworkCore;
using MSListF.Commands.Column.DeleteColumn;
using MSListF.DBContext;

namespace MSListF.Handler.Columns;

public class DeleteColumnHandler
{
    private readonly MSListContext _db;

    public DeleteColumnHandler(MSListContext db)
    {
        _db = db;
    }

    public async Task<DeleteColumnResult> HandleAsync(DeleteColumnCommand cmd,
                                                       CancellationToken ct = default)
    {
        // 1. Load column (AsNoTracking) để validate
        var column = await _db.Columns
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == cmd.ColumnId, ct)
            ?? throw new InvalidOperationException(
                $"Column {cmd.ColumnId} not found.");

        // 2. Kiểm tra list còn tồn tại
        var list = await _db.Lists
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == column.ListId && !l.IsDeleted, ct)
            ?? throw new InvalidOperationException(
                $"List {column.ListId} not found.");

        // 3. Kiểm tra quyền
        await ValidateAccessAsync(column.ListId, list.OwnerId, cmd.DeletedBy, ct);

        // 4. Xóa ItemValues trước (ColumnConfiguration dùng Restrict, không cascade tự động)
        await _db.ItemValues
            .Where(iv => iv.ColumnId == cmd.ColumnId)
            .ExecuteDeleteAsync(ct);

        // 5. Xóa Column bằng tracked Remove để EF cập nhật identity map
        var tracked = await _db.Columns.FindAsync(new object[] { cmd.ColumnId }, ct);
        if (tracked is not null)
        {
            _db.Columns.Remove(tracked);
            await _db.SaveChangesAsync(ct);
        }

        return new DeleteColumnResult
        {
            ColumnId = column.Id,
            ListId = column.ListId
        };
    }

    // ── Access check ──────────────────────────────────────────────────────────

    private async Task ValidateAccessAsync(int listId, int listOwnerId,
                                            int userId, CancellationToken ct)
    {
        if (listOwnerId == userId)
            return;

        var hasAccess = await _db.Permissions
            .AsNoTracking()
            .AnyAsync(p => p.ListId == listId
                        && p.UserId == userId
                        && p.PermissionLevel == "CanEditList"
                        && (p.ExpiresAt == null || p.ExpiresAt > DateTime.UtcNow), ct);

        if (!hasAccess)
            throw new UnauthorizedAccessException(
                $"User {userId} does not have permission to delete columns on list {listId}.");
    }
}