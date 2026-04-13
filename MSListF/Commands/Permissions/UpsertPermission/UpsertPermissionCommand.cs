using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MSListF.Commands.Permissions.UpsertPermission
{
    public class UpsertPermissionCommand
    {
        public int ListId { get; set; }
        public int GrantedBy { get; set; }

        /// <summary>
        /// User sẽ được grant/update permission.
        /// </summary>
        public int TargetUserId { get; set; }

        /// <summary>
        /// CanEditList | CanEditItems | CanView
        /// </summary>
        public string PermissionLevel { get; set; } = default!;

        public DateTime? ExpiresAt { get; set; }
    }
}
