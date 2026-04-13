using Microsoft.EntityFrameworkCore;
using MSListF.Commands.Sharing.UpdateLink;
using MSListF.DBContext;

namespace MSListF.Handler.SharingLinks;

public class UpdateSharingLinkHandler
{
    private readonly MSListContext _db;

    public UpdateSharingLinkHandler(MSListContext db)
    {
        _db = db;
    }

    public async Task<UpdateSharingLinkResult> HandleAsync(UpdateSharingLinkCommand cmd,
                                                            CancellationToken ct = default)
    {
        var link = await ValidateAccessAsync(cmd.LinkId, cmd.UpdatedBy, ct);

        if (cmd.ExpiresAt.HasValue && cmd.ExpiresAt.Value <= DateTime.UtcNow)
            throw new ArgumentException("ExpiresAt must be a future date.");

        link.PasswordHash = cmd.PasswordHash;
        link.ExpiresAt = cmd.ExpiresAt;

        await _db.SaveChangesAsync(ct);

        return new UpdateSharingLinkResult
        {
            LinkId = link.Id,
            PasswordHash = link.PasswordHash,
            ExpiresAt = link.ExpiresAt
        };
    }

    // ── Validate access ───────────────────────────────────────────────────────

    private async Task<MSListF.Entities.SharingLink> ValidateAccessAsync(
        int linkId, int userId, CancellationToken ct)
    {
        var link = await _db.SharingLinks
            .Include(l => l.List)
            .FirstOrDefaultAsync(l => l.Id == linkId, ct)
            ?? throw new InvalidOperationException($"SharingLink {linkId} not found.");

        if (link.List.IsDeleted)
            throw new InvalidOperationException($"List {link.ListId} not found.");

        // Owner của list
        if (link.List.OwnerId == userId)
            return link;

        // CanEditList hoặc CanEditItems
        var hasAccess = await _db.Permissions
            .AsNoTracking()
            .AnyAsync(p => p.ListId == link.ListId
                        && p.UserId == userId
                        && (p.PermissionLevel == "CanEditList"
                         || p.PermissionLevel == "CanEditItems")
                        && (p.ExpiresAt == null || p.ExpiresAt > DateTime.UtcNow), ct);

        if (!hasAccess)
            throw new UnauthorizedAccessException(
                $"User {userId} does not have permission to update sharing link {linkId}.");

        return link;
    }
}