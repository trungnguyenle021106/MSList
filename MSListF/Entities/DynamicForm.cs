namespace MSListF.Entities;

public class DynamicForm
{
    public int Id { get; set; }
    public int ListId { get; set; }
    public string? HeaderFormattingJson { get; set; }
    public string? BodyFormattingJson { get; set; }
    public string? FooterFormattingJson { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime ModifiedAt { get; set; }

    // Navigation properties
    public ListEntity List { get; set; } = null!;
}
