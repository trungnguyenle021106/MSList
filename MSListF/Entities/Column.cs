namespace MSListF.Entities;

public class Column
{
    public int Id { get; set; }
    public int ListId { get; set; }
    public string Name { get; set; } = null!;
    public string InternalName { get; set; } = null!;
    public string? Description { get; set; }
    public string ColumnType { get; set; } = null!;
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
    public DateTime CreatedAt { get; set; }

    // Navigation properties
    public ListEntity List { get; set; } = null!;
    public ICollection<ItemValue> ItemValues { get; set; } = new List<ItemValue>();
    public ICollection<RuleEntity> TriggerRules { get; set; } = new List<RuleEntity>();
}
