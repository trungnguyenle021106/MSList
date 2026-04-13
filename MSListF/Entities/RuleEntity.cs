namespace MSListF.Entities;

public class RuleEntity
{
    public int Id { get; set; }
    public int ListId { get; set; }
    public string Name { get; set; } = null!;
    public bool IsActive { get; set; }
    public string TriggerType { get; set; } = null!;
    public int? TriggerColumnId { get; set; }
    public string? TriggerDateJson { get; set; }
    public string? ConditionsJson { get; set; }
    public string ActionsJson { get; set; } = null!;
    public DateTime CreatedAt { get; set; }

    // Navigation properties
    public ListEntity List { get; set; } = null!;
    public Column? TriggerColumn { get; set; }
}
