using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MSListF.Commands.Permissions.UpsertPermission
{
    public class UpsertPermissionResult
    {
        public int PermissionId { get; set; }
        public int ListId { get; set; }
        public int TargetUserId { get; set; }
        public string PermissionLevel { get; set; } = default!;
        public DateTime? ExpiresAt { get; set; }
        public bool WasCreated { get; set; }
    }
}
