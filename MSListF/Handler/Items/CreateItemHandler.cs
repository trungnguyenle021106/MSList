using Microsoft.EntityFrameworkCore;
using MSListF.Commands.Item.CreateItem;
using MSListF.DBContext;
using MSListF.Entities;

namespace MSListF.Handler.Items;

public class CreateItemHandler
{
    private readonly MSListContext _db;

    public CreateItemHandler(MSListContext db)
    {
        _db = db;
    }

    public async Task<CreateItemResult> HandleAsync(CreateItemCommand cmd,
                                                    CancellationToken ct = default)
    {
        await ValidateAccessAsync(cmd.ListId, cmd.CreatedBy, ct);

        var validColumnIds = await LoadValidColumnIdsAsync(cmd.ListId, ct);

        var item = CreateItem(cmd);
        _db.ListItems.Add(item);
        await _db.SaveChangesAsync(ct); // flush để có item.Id thật

        var values = BuildValues(item.Id, cmd.Values, validColumnIds);
        _db.ItemValues.AddRange(values);
        await _db.SaveChangesAsync(ct);

        return new CreateItemResult
        {
            ItemId = item.Id,
            ValueIds = values.Select(v => v.Id).ToList()
        };
    }

    // ── Validate access ───────────────────────────────────────────────────────

    private async Task ValidateAccessAsync(int listId, int userId, CancellationToken ct)
    {
        var list = await _db.Lists
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == listId && !l.IsDeleted, ct)
            ?? throw new InvalidOperationException($"List {listId} not found.");

        if (list.OwnerId == userId)
            return;

        var permission = await _db.Permissions
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.ListId == listId
                                   && p.UserId == userId
                                   && (p.ExpiresAt == null || p.ExpiresAt > DateTime.UtcNow), ct);

        var canEdit = permission?.PermissionLevel is "CanEditList" or "CanEditItems";

        if (!canEdit)
            throw new UnauthorizedAccessException(
                $"User {userId} does not have permission to add items to list {listId}.");
    }

    // ── Load valid columns ────────────────────────────────────────────────────

    // Lấy tập ColumnId hợp lệ của list — dùng để lọc value không thuộc list
    private async Task<HashSet<int>> LoadValidColumnIdsAsync(int listId, CancellationToken ct)
    {
        var ids = await _db.Columns
            .AsNoTracking()
            .Where(c => c.ListId == listId)
            .Select(c => c.Id)
            .ToListAsync(ct);

        return ids.ToHashSet();
    }

    // ── Build entities ────────────────────────────────────────────────────────

    private static ListItem CreateItem(CreateItemCommand cmd) => new()
    {
        ListId = cmd.ListId,
        CreatedAt = DateTime.UtcNow,
        CreatedBy = cmd.CreatedBy,
        ModifiedAt = DateTime.UtcNow,
        ModifiedBy = cmd.CreatedBy,
        IsDeleted = false
    };

    // Column không thuộc list → bỏ qua silently
    private static List<ItemValue> BuildValues(int itemId,
                                               List<ItemValueDto> dtos,
                                               HashSet<int> validColumnIds) =>
        dtos.Where(dto => validColumnIds.Contains(dto.ColumnId))
            .Select(dto => new ItemValue
            {
                ItemId = itemId,
                ColumnId = dto.ColumnId,
                TextValue = dto.TextValue,
                NumberValue = dto.NumberValue,
                DateTimeValue = dto.DateTimeValue,
                BoolValue = dto.BoolValue,
                JsonValue = dto.JsonValue,
                ValueType = dto.ValueType
            })
            .ToList();
}