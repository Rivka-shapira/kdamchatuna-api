using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace KdamChatuna.Core.Entities
{
    public class Appointment
    {
        public int Id { get; set; }
        public int SlotId { get; set; }
        public int BrideId { get; set; }
        public int BrideTaskId { get; set; }
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

        public ServiceSlot Slot { get; set; } = null!;
        public Member Bride { get; set; } = null!;
        public BrideTask BrideTask { get; set; } = null!;
    }
}
