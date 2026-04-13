namespace MSListF.Entities;

public class ViewEntity
{
    public int Id { get; set; }
    public int ListId { get; set; }
    public string Name { get; set; } = null!;
    public string ViewType { get; set; } = null!;
    public bool IsPublic { get; set; }
    public bool IsDefault { get; set; }
    public int OwnerId { get; set; }
    public string? ConfigJson { get; set; }
    public string? ViewFormattingJson { get; set; }
    public DateTime CreatedAt { get; set; }

    // Navigation properties
    public ListEntity List { get; set; } = null!;
    public User Owner { get; set; } = null!;
}
