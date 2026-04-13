namespace MSListF.Entities;

public class SharingLink
{
    public int Id { get; set; }
    public int ListId { get; set; }
    public string LinkToken { get; set; } = null!;
    public string Audience { get; set; } = null!;
    public string PermissionLevel { get; set; } = null!;
    public bool RequireSignIn { get; set; }
    public string? PasswordHash { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public int CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }

    // Navigation properties
    public ListEntity List { get; set; } = null!;
    public User CreatedByUser { get; set; } = null!;
}
