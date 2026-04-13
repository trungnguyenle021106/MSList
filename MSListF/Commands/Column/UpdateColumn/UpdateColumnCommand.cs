namespace MSListF.Commands.Column.UpdateColumn;

public class UpdateColumnCommand
{
    public int ColumnId { get; set; }
    public int UpdatedBy { get; set; }

    public string Name { get; set; } = default!;
    public string? Description { get; set; }
    public string ColumnType { get; set; } = default!;
    public int DisplayOrder { get; set; }
    public bool IsRequired { get; set; }
    public bool IsUnique { get; set; }
    public bool IsIndexed { get; set; }
    public decimal? DefaultWidth { get; set; }
    public string? DefaultValueJson { get; set; }
    public string? SettingsJson { get; set; }
    public string? ValidationJson { get; set; }
    public string? FormulaJson { get; set; }
    public string? ColumnFormattingJson { get; set; }
}