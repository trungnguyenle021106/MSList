using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MSListF.Commands.Comment.DeleteComment
{
    public class DeleteCommentCommand
    {
        /// <summary>ID của comment cần xóa.</summary>
        public int CommentId { get; set; }

        /// <summary>ID của người thực hiện xóa.</summary>
        public int DeletedBy { get; set; }
    }
}
