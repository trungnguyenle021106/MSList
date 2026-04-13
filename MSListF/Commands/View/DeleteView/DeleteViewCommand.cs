using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MSListF.Commands.View.DeleteView
{
    public class DeleteViewCommand
    {
        /// <summary>ID của view cần xóa.</summary>
        public int ViewId { get; set; }

        /// <summary>ID của người thực hiện xóa.</summary>
        public int DeletedBy { get; set; }
    }
}
