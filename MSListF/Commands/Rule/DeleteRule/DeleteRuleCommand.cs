using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MSListF.Commands.Rule.DeleteRule
{
    public class DeleteRuleCommand
    {
        /// <summary>ID của rule cần xóa.</summary>
        public int RuleId { get; set; }

        /// <summary>ID của người thực hiện xóa.</summary>
        public int DeletedBy { get; set; }
    }
}