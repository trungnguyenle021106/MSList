namespace MSListF.Commands.Item.UpdateItem;

public class UpdateItemCommand
{
    public int ItemId { get; set; }
    public int UpdatedBy { get; set; }

    /// <summary>
    /// Toàn bộ giá trị của row — handler sẽ upsert từng ItemValue.
    /// FE tự phân biệt đúng field (TextValue, NumberValue, ...) theo ColumnType.
    /// </summary>
    public List<ItemValueDto> Values { get; set; } = new();
}

public class ItemValueDto
{
    public int ColumnId { get; set; }
    public string ValueType { get; set; } = default!;

    public string? TextValue { get; set; }
    public decimal? NumberValue { get; set; }
    public DateTime? DateTimeValue { get; set; }
    public bool? BoolValue { get; set; }
    public string? JsonValue { get; set; }
}