using Microsoft.EntityFrameworkCore;
using MSListF.Commands.Rule.UpdateRule;
using MSListF.DBContext;

namespace MSListF.Handler.Rules;

public class UpdateRuleHandler
{
    private readonly MSListContext _db;

    public UpdateRuleHandler(MSListContext db)
    {
        _db = db;
    }

    public async Task<UpdateRuleResult> HandleAsync(UpdateRuleCommand cmd,
                                                     CancellationToken ct = default)
    {
        var rule = await ValidateAccessAsync(cmd.RuleId, cmd.UpdatedBy, ct);

        // Validate TriggerColumnId thuộc về cùng list nếu có
        if (cmd.TriggerColumnId.HasValue)
        {
            var columnExists = await _db.Columns
                .AsNoTracking()
                .AnyAsync(c => c.Id == cmd.TriggerColumnId.Value
                            && c.ListId == rule.ListId, ct);

            if (!columnExists)
                throw new InvalidOperationException(
                    $"Column {cmd.TriggerColumnId.Value} not found in list {rule.ListId}.");
        }

        rule.IsActive = cmd.IsActive;
        rule.TriggerColumnId = cmd.TriggerColumnId;
        rule.TriggerDateJson = cmd.TriggerDateJson;
        rule.ConditionsJson = cmd.ConditionsJson;
        rule.ActionsJson = cmd.ActionsJson;

        await _db.SaveChangesAsync(ct);

        return new UpdateRuleResult
        {
            RuleId = rule.Id,
            IsActive = rule.IsActive,
            TriggerColumnId = rule.TriggerColumnId,
            TriggerDateJson = rule.TriggerDateJson,
            ConditionsJson = rule.ConditionsJson,
            ActionsJson = rule.ActionsJson
        };
    }

    // ── Validate access ───────────────────────────────────────────────────────

    private async Task<MSListF.Entities.RuleEntity> ValidateAccessAsync(
        int ruleId, int userId, CancellationToken ct)
    {
        var rule = await _db.Rules
            .Include(r => r.List)
            .FirstOrDefaultAsync(r => r.Id == ruleId, ct)
            ?? throw new InvalidOperationException($"Rule {ruleId} not found.");

        if (rule.List.IsDeleted)
            throw new InvalidOperationException($"List {rule.ListId} not found.");

        // Owner của list
        if (rule.List.OwnerId == userId)
            return rule;

        // CanEditList
        var hasAccess = await _db.Permissions
            .AsNoTracking()
            .AnyAsync(p => p.ListId == rule.ListId
                        && p.UserId == userId
                        && p.PermissionLevel == "CanEditList"
                        && (p.ExpiresAt == null || p.ExpiresAt > DateTime.UtcNow), ct);

        if (!hasAccess)
            throw new UnauthorizedAccessException(
                $"User {userId} does not have permission to update rule {ruleId}.");

        return rule;
    }
}