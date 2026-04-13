namespace MSListF.Entities;

public class ListItem
{
    public int Id { get; set; }
    public int ListId { get; set; }
    public DateTime CreatedAt { get; set; }
    public int? CreatedBy { get; set; }
    public DateTime ModifiedAt { get; set; }
    public int? ModifiedBy { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public int? DeletedBy { get; set; }

    // Navigation properties
    public ListEntity List { get; set; } = null!;
    public User? CreatedByUser { get; set; }
    public User? ModifiedByUser { get; set; }
    public User? DeletedByUser { get; set; }
    public ICollection<ItemValue> ItemValues { get; set; } = new List<ItemValue>();
    public ICollection<Comment> Comments { get; set; } = new List<Comment>();
}
