namespace MSListF.Commands.Sharing.CreateLink;

public enum LinkAudience
{
    Anyone,
    ExistingAccess,
    SpecificPeople
}

public enum LinkPermissionLevel
{
    CanEditList,
    CanEditItems,
    CanView
}

public class CreateLinkCommand
{
    public int ListId { get; set; }
    public int CreatedBy { get; set; }

    public LinkAudience Audience { get; set; }
    public LinkPermissionLevel PermissionLevel { get; set; }

    public bool RequireSignIn { get; set; }
    public string? PlainTextPassword { get; set; }
    public DateTime? ExpiresAt { get; set; }

    // Chỉ dùng khi Audience = SpecificPeople
    public List<string> Emails { get; set; } = new();
}
