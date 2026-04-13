using Microsoft.EntityFrameworkCore;
using MSListF.Commands.Permissions.UpsertPermission;
using MSListF.DBContext;
using MSListF.Entities;

namespace MSListF.Handler.Permissions;

public class UpsertPermissionHandler
{
    private static readonly HashSet<string> ValidLevels = new()
    {
        "CanEditList",
        "CanEditItems",
        "CanView"
    };

    private readonly MSListContext _db;

    public UpsertPermissionHandler(MSListContext db)
    {
        _db = db;
    }

    public async Task<UpsertPermissionResult> HandleAsync(UpsertPermissionCommand cmd,
                                                           CancellationToken ct = default)
    {
        await ValidateAccessAsync(cmd.ListId, cmd.GrantedBy, ct);
        ValidateCommand(cmd);

        var existing = await _db.Permissions
            .FirstOrDefaultAsync(p => p.ListId == cmd.ListId
                                   && p.UserId == cmd.TargetUserId, ct);

        bool wasCreated;

        if (existing is null)
        {
            existing = new Permission
            {
                ListId = cmd.ListId,
                UserId = cmd.TargetUserId,
                PermissionLevel = cmd.PermissionLevel,
                GrantedBy = cmd.GrantedBy,
                GrantedAt = DateTime.UtcNow,
                ExpiresAt = cmd.ExpiresAt
            };
            _db.Permissions.Add(existing);
            wasCreated = true;
        }
        else
        {
            existing.PermissionLevel = cmd.PermissionLevel;
            existing.GrantedBy = cmd.GrantedBy;
            existing.GrantedAt = DateTime.UtcNow;
            existing.ExpiresAt = cmd.ExpiresAt;
            wasCreated = false;
        }

        await _db.SaveChangesAsync(ct);

        return new UpsertPermissionResult
        {
            PermissionId = existing.Id,
            ListId = existing.ListId,
            TargetUserId = existing.UserId,
            PermissionLevel = existing.PermissionLevel,
            ExpiresAt = existing.ExpiresAt,
            WasCreated = wasCreated
        };
    }

    // ── Validate access ───────────────────────────────────────────────────────

    private async Task ValidateAccessAsync(int listId, int userId, CancellationToken ct)
    {
        var list = await _db.Lists
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == listId && !l.IsDeleted, ct)
            ?? throw new InvalidOperationException($"List {listId} not found.");

        if (list.OwnerId != userId)
            throw new UnauthorizedAccessException(
                $"User {userId} does not have permission to manage access on list {listId}.");
    }

    // ── Validate command ──────────────────────────────────────────────────────

    private static void ValidateCommand(UpsertPermissionCommand cmd)
    {
        if (!ValidLevels.Contains(cmd.PermissionLevel))
            throw new ArgumentException(
                $"Invalid PermissionLevel '{cmd.PermissionLevel}'. " +
                $"Valid values: {string.Join(", ", ValidLevels)}.");

        if (cmd.ExpiresAt.HasValue && cmd.ExpiresAt.Value <= DateTime.UtcNow)
            throw new ArgumentException("ExpiresAt must be a future date.");

        if (cmd.TargetUserId == cmd.GrantedBy)
            throw new ArgumentException("Owner cannot change their own permission.");
    }
}