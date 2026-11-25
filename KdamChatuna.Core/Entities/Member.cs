using KdamChatuna.Core.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

namespace KdamChatuna.Core.Entities
{
    public class Member
    {
        public int Id { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string PasswordHash { get; set; } = string.Empty;
        public UserRole Role { get; set; }
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

        // כלות בלבד — היחס ההפוך ב-Wedding
        public Wedding? Wedding { get; set; }

        public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();
        public ICollection<Reminder> Reminders { get; set; } = new List<Reminder>();
        public ICollection<Vendor> OwnedVendors { get; set; } = new List<Vendor>();
    }
}
