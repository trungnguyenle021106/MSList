using System;

namespace MSListF.Commands.SharingLink.DeleteSharingLink
{
    public class DeleteSharingLinkCommand
    {
        /// <summary>ID của sharing link cần xóa.</summary>
        public int LinkId { get; set; }

        /// <summary>ID của người thực hiện yêu cầu xóa.</summary>
        public int DeletedBy { get; set; }
    }
}