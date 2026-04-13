using Microsoft.EntityFrameworkCore;
using MSListF.Commands.Rule.CreateRule;
using MSListF.DBContext;
using MSListF.Entities;
using System.Text.Json;

namespace MSListF.Handler.Rules;

public class CreateRuleHandler
{
    private readonly MSListContext _db;

    public CreateRuleHandler(MSListContext db)
    {
        _db = db;
    }

    public async Task<CreateRuleResult> HandleAsync(CreateRuleCommand cmd,
                                                    CancellationToken ct = default)
    {
        await ValidateAccessAsync(cmd.ListId, cmd.CreatedBy, ct);
        await ValidateTriggerAsync(cmd, ct);
        ValidateActions(cmd);

        var rule = BuildRule(cmd);
        _db.Rules.Add(rule);
        await _db.SaveChangesAsync(ct);

        return new CreateRuleResult
        {
            RuleId = rule.Id,
            Name = rule.Name,
            IsActive = rule.IsActive
        };
    }

    // ── Validate access ───────────────────────────────────────────────────────

    private async Task ValidateAccessAsync(int listId, int userId, CancellationToken ct)
    {
        var list = await _db.Lists
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == listId && !l.IsDeleted, ct)
            ?? throw new InvalidOperationException($"List {listId} not found.");

        var hasAccess = list.OwnerId == userId
            || await _db.Permissions
                .AsNoTracking()
                .AnyAsync(p => p.ListId == listId
                            && p.UserId == userId
                            && p.PermissionLevel == "CanEditList"
                            && (p.ExpiresAt == null || p.ExpiresAt > DateTime.UtcNow), ct);

        if (!hasAccess)
            throw new UnauthorizedAccessException(
                $"User {userId} does not have permission to create rules on list {listId}.");
    }

    // ── Validate trigger ──────────────────────────────────────────────────────

    private async Task ValidateTriggerAsync(CreateRuleCommand cmd, CancellationToken ct)
    {
        switch (cmd.TriggerType)
        {
            case RuleTriggerType.ItemModified:
                await ValidateColumnExistsAsync(cmd.ListId, cmd.TriggerColumnId,
                    "ItemModified requires a TriggerColumnId.", ct);
                break;

            case RuleTriggerType.DateApproaches:
                await ValidateColumnExistsAsync(cmd.ListId, cmd.TriggerColumnId,
                    "DateApproaches requires a TriggerColumnId.", ct);
                await ValidateDateTimeColumnAsync(cmd.TriggerColumnId!.Value, ct);
                ValidateDateTrigger(cmd.TriggerDate);
                break;

            case RuleTriggerType.ItemCreated:
            case RuleTriggerType.ItemDeleted:
                if (cmd.TriggerColumnId is not null)
                    throw new ArgumentException(
                        $"{cmd.TriggerType} does not use TriggerColumnId.");
                break;
        }
    }

    private async Task ValidateColumnExistsAsync(int listId, int? columnId,
                                                  string errorMessage, CancellationToken ct)
    {
        if (columnId is null)
            throw new ArgumentException(errorMessage);

        var exists = await _db.Columns
            .AsNoTracking()
            .AnyAsync(c => c.Id == columnId && c.ListId == listId, ct);

        if (!exists)
            throw new InvalidOperationException(
                $"Column {columnId} not found in list {listId}.");
    }

    private async Task ValidateDateTimeColumnAsync(int columnId, CancellationToken ct)
    {
        var column = await _db.Columns
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == columnId, ct);

        if (column?.ColumnType != "DateTime")
            throw new InvalidOperationException(
                $"Column {columnId} must be a DateTime column for DateApproaches trigger.");
    }

    private static void ValidateDateTrigger(RuleDateTriggerDto? triggerDate)
    {
        if (triggerDate is null)
            throw new ArgumentException("DateApproaches requires TriggerDate.");

        if (triggerDate.DaysBefore < 0)
            throw new ArgumentException("DaysBefore must be 0 or greater.");
    }

    // ── Validate actions ──────────────────────────────────────────────────────

    private static void ValidateActions(CreateRuleCommand cmd)
    {
        if (cmd.Actions.Count == 0)
            throw new ArgumentException("At least one action is required.");

        foreach (var action in cmd.Actions)
        {
            if (action.Recipients.Count == 0)
                throw new ArgumentException(
                    "Each action must have at least one recipient.");

            var invalidEmails = action.Recipients
                .Where(r => !r.Contains('@'))
                .ToList();

            if (invalidEmails.Count > 0)
                throw new ArgumentException(
                    $"Invalid email recipients: {string.Join(", ", invalidEmails)}");
        }
    }

    // ── Build entity ──────────────────────────────────────────────────────────

    private static RuleEntity BuildRule(CreateRuleCommand cmd) => new()
    {
        ListId = cmd.ListId,
        Name = cmd.Name.Trim(),
        IsActive = true,
        TriggerType = cmd.TriggerType.ToString(),
        TriggerColumnId = cmd.TriggerColumnId,
        TriggerDateJson = cmd.TriggerDate is null
            ? null
            : JsonSerializer.Serialize(cmd.TriggerDate),
        ConditionsJson = cmd.Conditions.Count > 0
            ? JsonSerializer.Serialize(cmd.Conditions)
            : null,
        ActionsJson = JsonSerializer.Serialize(cmd.Actions),
        CreatedAt = DateTime.UtcNow
    };
}