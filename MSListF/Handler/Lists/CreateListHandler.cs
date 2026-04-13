using Microsoft.EntityFrameworkCore;
using MSListF.Commands.List.CreateList;
using MSListF.DBContext;
using MSListF.Entities;
using System.Text.Json;

namespace MSListF.Handler.Lists;

public class CreateListHandler
{
    private readonly MSListContext _db;

    public CreateListHandler(MSListContext db)
    {
        _db = db;
    }

    public async Task<CreateListResult> HandleAsync(CreateListCommand cmd,
                                                    CancellationToken ct = default)
    {
        var list = CreateList(cmd);
        _db.Lists.Add(list);
        await _db.SaveChangesAsync(ct); // [1] flush để có list.Id thật

        var columns = new List<Column>();
        var items = new List<ListItem>();
        List<ItemValue> values ;
        var views = new List<ViewEntity>();
        var form = new DynamicForm();

        switch (cmd.ListType)
        {
            case CreateListType.Import:
                views.Add(CreateDefaultView(list.Id, cmd.OwnerId));
                form = CreateDefaultDynamicForm(list.Id);
                columns = BuildColumnsFromImport(list.Id, cmd.ImportColumns);
                _db.Views.AddRange(views);
                _db.DynamicForms.Add(form);
                _db.Columns.AddRange(columns);
                await _db.SaveChangesAsync(ct); // [2] flush để có column.Id thật

                items = BuildItems(list.Id, cmd.OwnerId, cmd.ImportItems.Count);
                _db.ListItems.AddRange(items);
                await _db.SaveChangesAsync(ct); // [3] flush để có item.Id thật

                values = BuildItemValuesFromImport(items, columns, cmd.ImportItems);
                _db.ItemValues.AddRange(values);
                await _db.SaveChangesAsync(ct); // [4] flush ItemValues
                break;

            case CreateListType.Template:
                var templateSource = await LoadSourceListAsync(cmd.TemplateId!.Value, ct,
                                                               fromTemplate: true);
                views = CloneViews(list.Id, cmd.OwnerId, templateSource.Views.ToList());
                form = CreateDefaultDynamicForm(list.Id);
                columns = CloneColumns(list.Id, templateSource.Columns.ToList());
                _db.Views.AddRange(views);
                _db.DynamicForms.Add(form);
                _db.Columns.AddRange(columns);
                await _db.SaveChangesAsync(ct); // [2] flush để có column.Id thật

                items = BuildItems(list.Id, cmd.OwnerId, templateSource.ListItems.Count);
                _db.ListItems.AddRange(items);
                await _db.SaveChangesAsync(ct); // [3] flush để có item.Id thật

                values = CloneItemValues(items, columns,
                                         templateSource.Columns.ToList(),
                                         templateSource.ListItems.ToList());
                _db.ItemValues.AddRange(values);
                await _db.SaveChangesAsync(ct); // [4] flush ItemValues
                break;

            case CreateListType.FromList:
                var fromSource = await LoadSourceListAsync(cmd.SourceListId!.Value, ct,
                                                           fromTemplate: false);
                views = CloneViews(list.Id, cmd.OwnerId, fromSource.Views.ToList());
                form = CloneDynamicForm(list.Id, fromSource.DynamicForms.FirstOrDefault());
                columns = CloneColumns(list.Id, fromSource.Columns.ToList());
                _db.Views.AddRange(views);
                _db.DynamicForms.Add(form);
                _db.Columns.AddRange(columns);
                await _db.SaveChangesAsync(ct); // [2] flush để có column.Id thật

                items = BuildItems(list.Id, cmd.OwnerId, fromSource.ListItems.Count);
                _db.ListItems.AddRange(items);
                await _db.SaveChangesAsync(ct); // [3] flush để có item.Id thật

                values = CloneItemValues(items, columns,
                                         fromSource.Columns.ToList(),
                                         fromSource.ListItems.ToList());
                _db.ItemValues.AddRange(values);
                await _db.SaveChangesAsync(ct); // [4] flush ItemValues
                break;
        }

        return new CreateListResult
        {
            ListId = list.Id,
            DefaultViewId = views.FirstOrDefault()?.Id ?? 0,
            DynamicFormId = form.Id,
            ColumnIds = columns.Select(c => c.Id).ToList(),
            ListItemIds = items.Select(i => i.Id).ToList()
        };
    }

    // ── Create new ────────────────────────────────────────────────────────────

    private ListEntity CreateList(CreateListCommand cmd) => new()
    {
        Name = cmd.Name.Trim(),
        Description = cmd.Description,
        OwnerId = cmd.OwnerId,
        IconJson = cmd.IconJson,
        ColorJson = cmd.ColorJson,
        CreatedAt = DateTime.UtcNow,
        ModifiedAt = DateTime.UtcNow,
        IsDeleted = false
    };

    private ViewEntity CreateDefaultView(int listId, int ownerId) => new()
    {
        ListId = listId,
        Name = "All items",
        ViewType = "Grid",
        IsPublic = false,
        OwnerId = ownerId,
        ConfigJson = JsonSerializer.Serialize(new { columns = Array.Empty<object>() }),
        CreatedAt = DateTime.UtcNow
    };

    private DynamicForm CreateDefaultDynamicForm(int listId) => new()
    {
        ListId = listId,
        CreatedAt = DateTime.UtcNow,
        ModifiedAt = DateTime.UtcNow
    };

    // ── Import ────────────────────────────────────────────────────────────────

    private List<Column> BuildColumnsFromImport(int listId, List<ColumnImportDto> dtos) =>
        dtos.Select(dto => new Column
        {
            ListId = listId,
            Name = dto.Name,
            InternalName = dto.InternalName,
            ColumnType = dto.ColumnType,
            DisplayOrder = dto.DisplayOrder,
            SettingsJson = dto.SettingsJson,
            CreatedAt = DateTime.UtcNow
        }).ToList();

    // Tạo ListItem trước — chưa gắn value, chỉ cần đúng số lượng
    // Sau khi SaveChanges mới có item.Id thật để dùng cho ItemValue
    private List<ListItem> BuildItems(int listId, int userId, int count) =>
        Enumerable.Range(0, count)
            .Select(_ => new ListItem
            {
                ListId = listId,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId,
                ModifiedAt = DateTime.UtcNow,
                ModifiedBy = userId,
                IsDeleted = false
            })
            .ToList();

    // Gọi SAU khi items đã được SaveChanges — lúc này item.Id đã có giá trị thật
    private List<ItemValue> BuildItemValuesFromImport(List<ListItem> items,
                                                       List<Column> columns,
                                                       List<ListItemImportDto> rows)
    {
        var colMap = columns.ToDictionary(c => c.InternalName);
        var values = new List<ItemValue>();

        for (var i = 0; i < rows.Count; i++)
        {
            var itemId = items[i].Id; // Id thật sau khi đã SaveChanges
            var rowValues = rows[i].Values
                .Where(v => colMap.ContainsKey(v.ColumnInternalName))
                .Select(v => new ItemValue
                {
                    ItemId = itemId,
                    ColumnId = colMap[v.ColumnInternalName].Id,
                    TextValue = v.TextValue,
                    NumberValue = v.NumberValue,
                    DateTimeValue = v.DateTimeValue,
                    BoolValue = v.BoolValue,
                    JsonValue = v.JsonValue,
                    ValueType = v.ValueType
                });

            values.AddRange(rowValues);
        }

        return values;
    }

    // ── Clone ─────────────────────────────────────────────────────────────────

    private List<Column> CloneColumns(int newListId, List<Column> sourceColumns) =>
        sourceColumns.Select(src => new Column
        {
            ListId = newListId,
            Name = src.Name,
            InternalName = src.InternalName,
            Description = src.Description,
            ColumnType = src.ColumnType,
            DisplayOrder = src.DisplayOrder,
            IsRequired = src.IsRequired,
            IsUnique = src.IsUnique,
            IsIndexed = src.IsIndexed,
            DefaultWidth = src.DefaultWidth,
            DefaultValueJson = src.DefaultValueJson,
            SettingsJson = src.SettingsJson,
            ValidationJson = src.ValidationJson,
            FormulaJson = src.FormulaJson,
            ColumnFormattingJson = src.ColumnFormattingJson,
            CreatedAt = DateTime.UtcNow
        }).ToList();

    private List<ViewEntity> CloneViews(int newListId, int newOwnerId, List<ViewEntity> sourceViews) =>
        sourceViews.Select(src => new ViewEntity
        {
            ListId = newListId,
            Name = src.Name,
            ViewType = src.ViewType,
            IsPublic = src.IsPublic,
            OwnerId = newOwnerId,
            ConfigJson = src.ConfigJson,
            ViewFormattingJson = src.ViewFormattingJson,
            CreatedAt = DateTime.UtcNow
        }).ToList();

    private DynamicForm CloneDynamicForm(int newListId, DynamicForm? source)
    {
        if (source is null)
            return CreateDefaultDynamicForm(newListId);

        return new DynamicForm
        {
            ListId = newListId,
            HeaderFormattingJson = source.HeaderFormattingJson,
            BodyFormattingJson = source.BodyFormattingJson,
            FooterFormattingJson = source.FooterFormattingJson,
            CreatedAt = DateTime.UtcNow,
            ModifiedAt = DateTime.UtcNow
        };
    }

    // Gọi SAU khi cả items lẫn columns mới đã được SaveChanges
    // — lúc này item.Id và column.Id đều là giá trị thật
    private List<ItemValue> CloneItemValues(List<ListItem> newItems,
                                             List<Column> newColumns,
                                             List<Column> sourceColumns,
                                             List<ListItem> sourceItems)
    {
        // Map ColumnId cũ → ColumnId mới theo InternalName
        var colIdMap = sourceColumns
            .Join(newColumns,
                  src => src.InternalName,
                  neu => neu.InternalName,
                  (src, neu) => new { OldId = src.Id, NewId = neu.Id })
            .ToDictionary(x => x.OldId, x => x.NewId);

        var values = new List<ItemValue>();

        // sourceItems và newItems có cùng thứ tự và số lượng
        for (var i = 0; i < sourceItems.Count; i++)
        {
            var newItemId = newItems[i].Id; // Id thật sau SaveChanges
            var srcItemValues = sourceItems[i].ItemValues;

            var cloned = srcItemValues
                .Where(v => colIdMap.ContainsKey(v.ColumnId))
                .Select(v => new ItemValue
                {
                    ItemId = newItemId,
                    ColumnId = colIdMap[v.ColumnId],
                    TextValue = v.TextValue,
                    NumberValue = v.NumberValue,
                    DateTimeValue = v.DateTimeValue,
                    BoolValue = v.BoolValue,
                    JsonValue = v.JsonValue,
                    ValueType = v.ValueType
                });

            values.AddRange(cloned);
        }

        return values;
    }

    // ── Load source list ──────────────────────────────────────────────────────

    private async Task<ListEntity> LoadSourceListAsync(int id, CancellationToken ct, bool fromTemplate)
    {
        var listId = id;

        if (fromTemplate)
        {
            var template = await _db.ListTemplates
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Id == id, ct)
                ?? throw new InvalidOperationException($"Template {id} not found.");

            // Dùng ?? throw để gán giá trị hoặc bắn lỗi ngay tại chỗ, loại bỏ if lồng
            listId = template.SourceListId
                ?? throw new InvalidOperationException($"Template {id} does not have a source list.");
        }

        return await _db.Lists
            .AsNoTracking()
            .Include(l => l.Columns)
            .Include(l => l.Views)
            .Include(l => l.DynamicForms)
            .Include(l => l.ListItems)
                .ThenInclude(i => i.ItemValues)
            .FirstOrDefaultAsync(l => l.Id == listId && !l.IsDeleted, ct)
            ?? throw new InvalidOperationException($"Source list {listId} not found.");
    }
}