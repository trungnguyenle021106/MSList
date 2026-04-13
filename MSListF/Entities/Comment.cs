namespace MSListF.Entities;

public class Comment
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public int UserId { get; set; }
    public string Content { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
    public bool IsDeleted { get; set; }

    // Navigation properties
    public ListItem Item { get; set; } = null!;
    public User User { get; set; } = null!;
}
