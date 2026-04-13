namespace MSListF.Entities;

public class Permission
{
    public int Id { get; set; }
    public int ListId { get; set; }
    public int UserId { get; set; }
    public string PermissionLevel { get; set; } = null!;
    public int? GrantedBy { get; set; }
    public DateTime GrantedAt { get; set; }
    public DateTime? ExpiresAt { get; set; }

    // Navigation properties
    public ListEntity List { get; set; } = null!;
    public User User { get; set; } = null!;
}
