

namespace MSListF.Commands.Sharing.UpdateLink
{
    public class UpdateSharingLinkCommand
    {
        public int LinkId { get; set; }
        public int UpdatedBy { get; set; }

        public string? PasswordHash { get; set; }
        public DateTime? ExpiresAt { get; set; }
    }
}
