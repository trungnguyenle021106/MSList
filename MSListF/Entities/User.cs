namespace MSListF.Entities;

public class User
{
    public int Id { get; set; }
    public string UserName { get; set; } = null!;
    public string Email { get; set; } = null!;
    public string? DisplayName { get; set; }
    public string? PhotoUrl { get; set; }
    public DateTime CreatedAt { get; set; }

    // Navigation properties
    public ICollection<ListEntity> OwnedLists { get; set; } = new List<ListEntity>();
    public ICollection<ListItem> CreatedItems { get; set; } = new List<ListItem>();
    public ICollection<ListItem> ModifiedItems { get; set; } = new List<ListItem>();
    public ICollection<ListItem> DeletedItems { get; set; } = new List<ListItem>();
    public ICollection<ViewEntity> Views { get; set; } = new List<ViewEntity>();
    public ICollection<Comment> Comments { get; set; } = new List<Comment>();
    public ICollection<Permission> Permissions { get; set; } = new List<Permission>();
    public ICollection<SharingLink> SharingLinks { get; set; } = new List<SharingLink>();
    public ICollection<ListTemplate> ListTemplates { get; set; } = new List<ListTemplate>();
}
