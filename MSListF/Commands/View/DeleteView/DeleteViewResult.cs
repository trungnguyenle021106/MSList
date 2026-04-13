using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MSListF.Commands.View.DeleteView
{
    public class DeleteViewResult
    {
        /// <summary>ID của view vừa bị xóa.</summary>
        public int ViewId { get; set; }

        /// <summary>ID của list chứa view đó.</summary>
        public int ListId { get; set; }
    }

}
