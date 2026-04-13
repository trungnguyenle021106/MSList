using Microsoft.EntityFrameworkCore;
using MSListF.Commands.Item.UpdateItem;
using MSListF.DBContext;
using MSListF.Entities;

namespace MSListF.Handler.Items;

public class UpdateItemHandler
{
    private readonly MSListContext _db;

    public UpdateItemHandler(MSListContext db)
    {
        _db = db;
    }

    public async Task<UpdateItemResult> HandleAsync(UpdateItemCommand cmd,
                                                     CancellationToken ct = default)
    {
        var item = await ValidateAccessAsync(cmd.ItemId, cmd.UpdatedBy, ct);

        // Load existing ItemValues của item này
        var existing = await _db.ItemValues
            .Where(v => v.ItemId == cmd.ItemId)
            .ToListAsync(ct);

        foreach (var dto in cmd.Values)
        {
            var itemValue = existing.FirstOrDefault(v => v.ColumnId == dto.ColumnId);

            if (itemValue is null)
            {
                // Insert mới
                itemValue = new ItemValue
                {
                    ItemId = cmd.ItemId,
                    ColumnId = dto.ColumnId,
                    ValueType = dto.ValueType
                };
                ApplyValue(itemValue, dto);
                _db.ItemValues.Add(itemValue);
            }
            else
            {
                // Update existing
                itemValue.ValueType = dto.ValueType;
                ApplyValue(itemValue, dto);
            }
        }

        item.ModifiedAt = DateTime.UtcNow;
        item.ModifiedBy = cmd.UpdatedBy;

        await _db.SaveChangesAsync(ct);

        return new UpdateItemResult
        {
            ItemId = item.Id,
            ModifiedAt = item.ModifiedAt,
            UpdatedValues = cmd.Values.Select(v => new UpdatedValueResult
            {
                ColumnId = v.ColumnId,
                ValueType = v.ValueType
            }).ToList()
        };
    }

    // ── Validate access ───────────────────────────────────────────────────────

    private async Task<ListItem> ValidateAccessAsync(int itemId, int userId, CancellationToken ct)
    {
        var item = await _db.ListItems
            .Include(i => i.List)
            .FirstOrDefaultAsync(i => i.Id == itemId && !i.IsDeleted, ct)
            ?? throw new InvalidOperationException($"Item {itemId} not found.");

        if (item.List.IsDeleted)
            throw new InvalidOperationException($"List {item.ListId} not found.");

        // Owner của list
        if (item.List.OwnerId == userId)
            return item;

        // CanEditList hoặc CanEditItems
        var hasAccess = await _db.Permissions
            .AsNoTracking()
            .AnyAsync(p => p.ListId == item.ListId
                        && p.UserId == userId
                        && (p.PermissionLevel == "CanEditList"
                         || p.PermissionLevel == "CanEditItems")
                        && (p.ExpiresAt == null || p.ExpiresAt > DateTime.UtcNow), ct);

        if (!hasAccess)
            throw new UnauthorizedAccessException(
                $"User {userId} does not have permission to update item {itemId}.");

        return item;
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static void ApplyValue(ItemValue itemValue, ItemValueDto dto)
    {
        itemValue.TextValue = dto.TextValue;
        itemValue.NumberValue = dto.NumberValue;
        itemValue.DateTimeValue = dto.DateTimeValue;
        itemValue.BoolValue = dto.BoolValue;
        itemValue.JsonValue = dto.JsonValue;
    }
}