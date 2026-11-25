using KdamChatuna.Core.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace KdamChatuna.Core.Entities
{
    public class ServiceSlot
    {
        public int Id { get; set; }
        public int VendorId { get; set; }
        public DateTime StartTimeUtc { get; set; }
        public DateTime EndTimeUtc { get; set; }
        public SlotStatus Status { get; set; } = SlotStatus.Available;

        // concurrency token — מוחלף אוטומטית ב-SaveChangesAsync של AppDbContext.
        // ההגדרה (IsConcurrencyToken) נמצאת ב-Data, לא כאן — Core לא תלוי ב-EF.
        public Guid Version { get; set; } = Guid.NewGuid();

        public Vendor Vendor { get; set; } = null!;
        public Appointment? Appointment { get; set; }
    }
}
