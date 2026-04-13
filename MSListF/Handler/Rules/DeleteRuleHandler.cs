using Microsoft.EntityFrameworkCore;
using MSListF.Commands.Rule.DeleteRule;
using MSListF.DBContext;

namespace MSListF.Handler.Rules;

public class DeleteRuleHandler
{
    private readonly MSListContext _db;

    public DeleteRuleHandler(MSListContext db)
    {
        _db = db;
    }

    public async Task<DeleteRuleResult> HandleAsync(DeleteRuleCommand cmd,
                                                    CancellationToken ct = default)
    {
        // 1. Load rule (AsNoTracking) để validate
        var rule = await _db.Rules // Giả định DbSet trong MSListContext tên là Rules
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == cmd.RuleId, ct)
            ?? throw new InvalidOperationException(
                $"Rule {cmd.RuleId} not found.");

        // 2. Load list để biết OwnerId — list phải còn tồn tại
        var list = await _db.Lists
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == rule.ListId && !l.IsDeleted, ct)
            ?? throw new InvalidOperationException(
                $"List {rule.ListId} not found.");

        // 3. Kiểm tra quyền: owner list | CanEditList (Rule không có Author nên chỉ check quyền trên List)
        await ValidateAccessAsync(rule.ListId, list.OwnerId, cmd.DeletedBy, ct);

        // 4. Hard delete — tracked Remove để EF cập nhật identity map
        var tracked = await _db.Rules.FindAsync(new object[] { cmd.RuleId }, ct);
        if (tracked is not null)
        {
            _db.Rules.Remove(tracked);
            await _db.SaveChangesAsync(ct);
        }

        return new DeleteRuleResult
        {
            RuleId = rule.Id,
            ListId = rule.ListId
        };
    }

    // ── Access check ──────────────────────────────────────────────────────────

    private async Task ValidateAccessAsync(int listId, int listOwnerId,
                                           int userId,
                                           CancellationToken ct)
    {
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
                $"User {userId} does not have permission to delete rule on list {listId}.");
    }
}