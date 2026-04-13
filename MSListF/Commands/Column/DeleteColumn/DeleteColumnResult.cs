using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MSListF.Commands.Column.DeleteColumn
{
    public class DeleteColumnResult
    {
        /// <summary>ID của column vừa bị xóa.</summary>
        public int ColumnId { get; set; }

        /// <summary>ID của list chứa column đó.</summary>
        public int ListId { get; set; }
    }

}
