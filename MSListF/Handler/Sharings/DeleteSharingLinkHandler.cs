using Microsoft.EntityFrameworkCore;
using MSListF.Commands.SharingLink.DeleteSharingLink;
using MSListF.DBContext;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace MSListF.Handler.SharingLinks;

public class DeleteSharingLinkHandler
{
    private readonly MSListContext _db;

    public DeleteSharingLinkHandler(MSListContext db)
    {
        _db = db;
    }

    public async Task<DeleteSharingLinkResult> HandleAsync(DeleteSharingLinkCommand cmd,
                                                           CancellationToken ct = default)
    {
        // 1. Load sharing link (AsNoTracking) để validate
        var link = await _db.SharingLinks // Giả định DbSet tên là SharingLinks
            .AsNoTracking()
            .FirstOrDefaultAsync(sl => sl.Id == cmd.LinkId, ct)
            ?? throw new InvalidOperationException(
                $"Sharing Link {cmd.LinkId} not found.");

        // 2. Load list để biết OwnerId — list phải còn tồn tại
        var list = await _db.Lists
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == link.ListId && !l.IsDeleted, ct)
            ?? throw new InvalidOperationException(
                $"List {link.ListId} not found.");

        // 3. Kiểm tra quyền: người tạo link | owner list | người có quyền CanEditList
        await ValidateAccessAsync(link.ListId, list.OwnerId, link.CreatedBy, cmd.DeletedBy, ct);

        // 4. Hard delete — tracked Remove để EF cập nhật identity map
        var tracked = await _db.SharingLinks.FindAsync(new object[] { cmd.LinkId }, ct);
        if (tracked is not null)
        {
            _db.SharingLinks.Remove(tracked);
            await _db.SaveChangesAsync(ct);
        }

        return new DeleteSharingLinkResult
        {
            LinkId = link.Id,
            ListId = link.ListId
        };
    }

    // ── Access check ──────────────────────────────────────────────────────────

    private async Task ValidateAccessAsync(int listId, int listOwnerId,
                                           int linkCreatorId, int userId,
                                           CancellationToken ct)
    {
        // Người tạo ra link → được phép xóa
        if (linkCreatorId == userId)
            return;

        // Owner của list → được phép xóa mọi link trong list của mình
        if (listOwnerId == userId)
            return;

        // CanEditList còn hiệu lực → được phép xóa
        var hasAccess = await _db.Permissions
            .AsNoTracking()
            .AnyAsync(p => p.ListId == listId
                        && p.UserId == userId
                        && p.PermissionLevel == "CanEditList"
                        && (p.ExpiresAt == null || p.ExpiresAt > DateTime.UtcNow), ct);

        if (!hasAccess)
            throw new UnauthorizedAccessException(
                $"User {userId} does not have permission to delete sharing link on list {listId}.");
    }
}