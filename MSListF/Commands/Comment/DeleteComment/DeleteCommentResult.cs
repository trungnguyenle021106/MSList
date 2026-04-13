using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MSListF.Commands.Comment.DeleteComment
{
    public class DeleteCommentResult
    {
        /// <summary>ID của comment vừa bị xóa.</summary>
        public int CommentId { get; set; }

        /// <summary>ID của item chứa comment đó.</summary>
        public int ItemId { get; set; }
    }
}
