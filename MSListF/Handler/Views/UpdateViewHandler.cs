using Microsoft.EntityFrameworkCore;
using MSListF.Commands.View.UpdateView;
using MSListF.DBContext;

namespace MSListF.Handler.Views;

public class UpdateViewHandler
{
    private readonly MSListContext _db;

    public UpdateViewHandler(MSListContext db)
    {
        _db = db;
    }

    public async Task<UpdateViewResult> HandleAsync(UpdateViewCommand cmd,
                                                     CancellationToken ct = default)
    {
        var view = await ValidateAccessAsync(cmd.ViewId, cmd.UpdatedBy, ct);

        // Validate quyền TRƯỚC — nếu throw thì chưa chạm DB gì cả
        if (cmd.IsDefault == true)
        {
            await ValidateCanSetDefaultAsync(view.ListId, cmd.UpdatedBy, view.List.OwnerId, ct);

            // Unset view default cũ bằng tracked entity — cùng SaveChangesAsync bên dưới
            var currentDefault = await _db.Views
                .FirstOrDefaultAsync(v => v.ListId == view.ListId
                                       && v.IsDefault
                                       && v.Id != cmd.ViewId, ct);

            if (currentDefault is not null)
                currentDefault.IsDefault = false;

            view.IsDefault = true;
        }

        view.Name = cmd.Name.Trim();
        view.ConfigJson = cmd.ConfigJson;
        view.ViewFormattingJson = cmd.ViewFormattingJson;

        // Một lần SaveChangesAsync duy nhất — atomic
        await _db.SaveChangesAsync(ct);

        return new UpdateViewResult
        {
            ViewId = view.Id,
            Name = view.Name,
            IsPublic = view.IsPublic,
            IsDefault = view.IsDefault,
            ConfigJson = view.ConfigJson,
            ViewFormattingJson = view.ViewFormattingJson
        };
    }

    // ── Validate access ───────────────────────────────────────────────────────

    private async Task<MSListF.Entities.ViewEntity> ValidateAccessAsync(
        int viewId, int userId, CancellationToken ct)
    {
        var view = await _db.Views
            .Include(v => v.List)
            .FirstOrDefaultAsync(v => v.Id == viewId, ct)
            ?? throw new InvalidOperationException($"View {viewId} not found.");

        if (view.List.IsDeleted)
            throw new InvalidOperationException($"List {view.ListId} not found.");

        // Owner của view
        if (view.OwnerId == userId)
            return view;

        // Owner của list
        if (view.List.OwnerId == userId)
            return view;

        // CanEditList còn hiệu lực
        var hasAccess = await _db.Permissions
            .AsNoTracking()
            .AnyAsync(p => p.ListId == view.ListId
                        && p.UserId == userId
                        && p.PermissionLevel == "CanEditList"
                        && (p.ExpiresAt == null || p.ExpiresAt > DateTime.UtcNow), ct);

        if (!hasAccess)
            throw new UnauthorizedAccessException(
                $"User {userId} does not have permission to update view {viewId}.");

        return view;
    }

    // ── Validate quyền set default ────────────────────────────────────────────

    /// Chỉ owner list hoặc CanEditList mới được set IsDefault = true.
    /// Owner view thường (không có 2 quyền trên) bị từ chối.
    private async Task ValidateCanSetDefaultAsync(int listId, int userId,
                                                   int listOwnerId, CancellationToken ct)
    {
        if (listOwnerId == userId)
            return;

        var hasEditList = await _db.Permissions
            .AsNoTracking()
            .AnyAsync(p => p.ListId == listId
                        && p.UserId == userId
                        && p.PermissionLevel == "CanEditList"
                        && (p.ExpiresAt == null || p.ExpiresAt > DateTime.UtcNow), ct);

        if (!hasEditList)
            throw new UnauthorizedAccessException(
                $"User {userId} does not have permission to set the default view on list {listId}.");
    }


}