using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace KdamChatuna.Core.Enums;
public enum UserRole
{
    Bride = 1,
    Vendor = 2,
    Admin = 3
}

public enum TaskStatus
{
    Pending = 1,
    InProgress = 2,
    Completed = 3,
    Cancelled = 4
}

public enum PartOfDay
{
    Morning = 1,
    Noon = 2,
    Afternoon = 3,
    Evening = 4
}

public enum SlotStatus
{
    Available = 1,
    Booked = 2,
    Blocked = 3
}

public enum AppointmentStatus
{
    Scheduled = 1,
    Cancelled = 2,
    Completed = 3
}

public enum ReminderType
{
    Task = 1,
    Appointment = 2
}

