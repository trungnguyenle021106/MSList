using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MSListF.Commands.List.DeleteList
{
    public class DeleteListCommand
    {
        public int ListId { get; set; }
        public int DeletedBy { get; set; }
    }
}
