namespace MSListF.Commands.Column.UpdateColumn;

public class UpdateColumnResult
{
    public int ColumnId { get; set; }
    public string Name { get; set; } = default!;
    public string ColumnType { get; set; } = default!;
    public int DisplayOrder { get; set; }
    public bool IsRequired { get; set; }
    public bool IsUnique { get; set; }
    public bool IsIndexed { get; set; }
}