using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace KdamChatuna.Core.Entities
{
    public class Reminder
    {
        public int Id { get; set; }
        public int BrideId { get; set; }
        public int? TaskId { get; set; }
        public DateTime RemindAtUtc { get; set; }
        public bool IsActive { get; set; } = true;
        public string Message { get; set; } = string.Empty;

        public Member Bride { get; set; } = null!;
        public BrideTask? Task { get; set; }
    }
}
