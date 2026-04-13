namespace MSListF.Commands.Sharing.UpdateLink
{
    public class UpdateSharingLinkResult
    {
        public int LinkId { get; set; }
        public string? PasswordHash { get; set; }
        public DateTime? ExpiresAt { get; set; }
    }

}
