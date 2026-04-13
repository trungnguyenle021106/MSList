using System;

namespace MSListF.Commands.SharingLink.DeleteSharingLink
{
    public class DeleteSharingLinkResult
    {
        /// <summary>ID của link vừa bị xóa.</summary>
        public int LinkId { get; set; }

        /// <summary>ID của list chứa link đó.</summary>
        public int ListId { get; set; }
    }
}