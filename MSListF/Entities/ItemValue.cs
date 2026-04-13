namespace MSListF.Entities;

public class ItemValue
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public int ColumnId { get; set; }
    public string? TextValue { get; set; }
    public decimal? NumberValue { get; set; }
    public DateTime? DateTimeValue { get; set; }
    public bool? BoolValue { get; set; }
    public string? JsonValue { get; set; }
    public string ValueType { get; set; } = null!;

    // Navigation properties
    public ListItem Item { get; set; } = null!;
    public Column Column { get; set; } = null!;
}
