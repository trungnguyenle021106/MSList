namespace MSListF.Entities;

public class ListEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public int OwnerId { get; set; }
    public string? IconJson { get; set; }
    public string? ColorJson { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime ModifiedAt { get; set; }
    public bool IsDeleted { get; set; }

    // Navigation properties
    public User Owner { get; set; } = null!;
    public ICollection<Column> Columns { get; set; } = new List<Column>();
    public ICollection<ListItem> ListItems { get; set; } = new List<ListItem>();
    public ICollection<ViewEntity> Views { get; set; } = new List<ViewEntity>();
    public ICollection<RuleEntity> Rules { get; set; } = new List<RuleEntity>();
    public ICollection<DynamicForm> DynamicForms { get; set; } = new List<DynamicForm>();
    public ICollection<Permission> Permissions { get; set; } = new List<Permission>();
    public ICollection<SharingLink> SharingLinks { get; set; } = new List<SharingLink>();
}