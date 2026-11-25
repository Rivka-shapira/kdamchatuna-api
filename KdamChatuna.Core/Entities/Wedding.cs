using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace KdamChatuna.Core.Entities
{
    public class Wedding
    {
        public int Id { get; set; }
        public int BrideId { get; set; }
        public DateOnly EngagementDate { get; set; }
        public DateOnly WeddingDate { get; set; }

        public Member Bride { get; set; } = null!;
        public ICollection<BrideTask> Tasks { get; set; } = new List<BrideTask>();
    }
}
