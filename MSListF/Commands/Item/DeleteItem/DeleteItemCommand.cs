using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MSListF.Commands.Item.DeleteItem
{
    public class DeleteItemCommand
    {
        /// <summary>ID của item cần xóa.</summary>
        public int ItemId { get; set; }

        /// <summary>ID của người thực hiện xóa.</summary>
        public int DeletedBy { get; set; }
    }
}
