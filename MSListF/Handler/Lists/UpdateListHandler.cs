using Microsoft.EntityFrameworkCore;
using MSListF.Commands.List.UpdateList;
using MSListF.DBContext;

namespace MSListF.Handler.Lists;

public class UpdateListHandler
{
    private readonly MSListContext _db;

    public UpdateListHandler(MSListContext db)
    {
        _db = db;
    }

    public async Task<UpdateListResult> HandleAsync(UpdateListCommand cmd,
                                                     CancellationToken ct = default)
    {
        var (list, isOwner) = await ValidateAccessAsync(cmd.ListId, cmd.UpdatedBy, ct);

        // IsDeleted chỉ Owner mới được thay đổi
        if (cmd.IsDeleted.HasValue && !isOwner)
            throw new UnauthorizedAccessException(
                $"User {cmd.UpdatedBy} does not have permission to change IsDeleted on list {cmd.ListId}.");

        // Apply changes
        list.Name = cmd.Name.Trim();
        list.Description = cmd.Description;
        list.IconJson = cmd.IconJson;
        list.ColorJson = cmd.ColorJson;
        list.ModifiedAt = DateTime.UtcNow;

        if (cmd.IsDeleted.HasValue)
            list.IsDeleted = cmd.IsDeleted.Value;

        await _db.SaveChangesAsync(ct);

        return new UpdateListResult
        {
            ListId = list.Id,
            Name = list.Name,
            Description = list.Description,
            IconJson = list.IconJson,
            ColorJson = list.ColorJson,
            IsDeleted = list.IsDeleted,
            ModifiedAt = list.ModifiedAt
        };
    }

    // ── Validate access ───────────────────────────────────────────────────────

    /// <returns>(list entity, isOwner)</returns>
    private async Task<(MSListF.Entities.ListEntity list, bool isOwner)> ValidateAccessAsync(
        int listId, int userId, CancellationToken ct)
    {
        var list = await _db.Lists
            .FirstOrDefaultAsync(l => l.Id == listId && !l.IsDeleted, ct)
            ?? throw new InvalidOperationException($"List {listId} not found.");

        if (list.OwnerId == userId)
            return (list, true);

        var hasAccess = await _db.Permissions
            .AsNoTracking()
            .AnyAsync(p => p.ListId == listId
                        && p.UserId == userId
                        && p.PermissionLevel == "CanEditList"
                        && (p.ExpiresAt == null || p.ExpiresAt > DateTime.UtcNow), ct);

        if (!hasAccess)
            throw new UnauthorizedAccessException(
                $"User {userId} does not have permission to update list {listId}.");

        return (list, false);
    }
}