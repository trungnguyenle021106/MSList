namespace MSListF.Commands.List.CreateList;

public enum CreateListType
{
    Import,
    FromList,   // clone từ list có sẵn của user
    Template    // clone từ source list của template (kể cả blank template)
}

public class ColumnImportDto
{
    public string Name { get; set; } = default!;
    public string InternalName { get; set; } = default!;
    public string ColumnType { get; set; } = default!;
    public int DisplayOrder { get; set; }
    public string? SettingsJson { get; set; }
}

public class ItemValueImportDto
{
    public string ColumnInternalName { get; set; } = default!;
    public string? TextValue { get; set; }
    public decimal? NumberValue { get; set; }
    public DateTime? DateTimeValue { get; set; }
    public bool? BoolValue { get; set; }
    public string? JsonValue { get; set; }
    public string ValueType { get; set; } = default!;
}

public class ListItemImportDto
{
    public List<ItemValueImportDto> Values { get; set; } = new();
}

public class CreateListCommand
{
    // ── Common ───────────────────────────────────────────────────────────────
    public int OwnerId { get; set; }
    public string Name { get; set; } = default!;
    public string? Description { get; set; }
    public string? IconJson { get; set; }
    public string? ColorJson { get; set; }
    public CreateListType ListType { get; set; }

    // ── Import ───────────────────────────────────────────────────────────────
    public List<ColumnImportDto> ImportColumns { get; set; } = new();
    public List<ListItemImportDto> ImportItems { get; set; } = new();

    // ── FromList ─────────────────────────────────────────────────────────────
    public int? SourceListId { get; set; }

    // ── Template ─────────────────────────────────────────────────────────────
    public int? TemplateId { get; set; }
}