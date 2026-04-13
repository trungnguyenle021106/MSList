using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MSListF.Commands.Rule.DeleteRule
{
    public class DeleteRuleResult
    {
        /// <summary>ID của rule vừa bị xóa.</summary>
        public int RuleId { get; set; }

        /// <summary>ID của list chứa rule đó.</summary>
        public int ListId { get; set; }
    }
}