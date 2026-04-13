using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MSListF.Commands.Column.DeleteColumn
{
    public class DeleteColumnCommand
    {
        /// <summary>ID của column cần xóa.</summary>
        public int ColumnId { get; set; }

        /// <summary>ID của người thực hiện xóa.</summary>
        public int DeletedBy { get; set; }
    }
}
