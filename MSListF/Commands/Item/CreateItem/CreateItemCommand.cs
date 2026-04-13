namespace MSListF.Commands.Item.CreateItem;

public class ItemValueDto
{
    public int ColumnId { get; set; }
    public string? TextValue { get; set; }
    public decimal? NumberValue { get; set; }
    public DateTime? DateTimeValue { get; set; }
    public bool? BoolValue { get; set; }
    public string? JsonValue { get; set; }
    public string ValueType { get; set; } = default!;
}

public class CreateItemCommand
{
    public int ListId { get; set; }
    public int CreatedBy { get; set; }
    public List<ItemValueDto> Values { get; set; } = new();
}
