using KdamChatuna.Core.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using TaskStatus = KdamChatuna.Core.Enums.TaskStatus;

namespace KdamChatuna.Core.Entities
{
    public class BrideTask
    {
        public int Id { get; set; }
        public int WeddingId { get; set; }
        public string Title { get; set; } = string.Empty;
        public int EstimatedHours { get; set; }
        public DateOnly DueDate { get; set; }
        public PartOfDay PreferredPartOfDay { get; set; }
        public int? PreferredHour { get; set; }   // 0–23, אופציונלי
        public TaskStatus Status { get; set; } = TaskStatus.Pending;
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

        public Wedding Wedding { get; set; } = null!;
        public ICollection<Reminder> Reminders { get; set; } = new List<Reminder>();
        public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();
    }
}
