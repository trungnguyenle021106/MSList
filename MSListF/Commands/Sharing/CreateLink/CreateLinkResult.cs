using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MSListF.Commands.Sharing.CreateLink
{
    public class CreateLinkResult
    {
        public int SharingLinkId { get; set; }
        public string LinkToken { get; set; } = default!;
        public string ShareUrl { get; set; } = default!;

        // Chỉ có giá trị khi Audience = SpecificPeople
        public List<SpecificPersonResult> PermissionsGranted { get; set; } = new();
    }

    public class SpecificPersonResult
    {
        public string Email { get; set; } = default!;
        public int UserId { get; set; }
        public bool IsNewPermission { get; set; } // true = tạo mới, false = đã update
    }
}
