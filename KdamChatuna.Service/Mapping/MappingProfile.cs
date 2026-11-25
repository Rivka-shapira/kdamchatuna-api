using AutoMapper;
using KdamChatuna.Core.DTOs.Appointments;
using KdamChatuna.Core.DTOs.Reminders;
using KdamChatuna.Core.DTOs.Tasks;
using KdamChatuna.Core.DTOs.Vendors;
using KdamChatuna.Core.Entities;

namespace KdamChatuna.Service.Mapping;

/// <summary>
/// כל המיפויים בין ישויות ל-DTOs במקום אחד (סעיף 8 בקורס).
/// הישויות לא יוצאות מהשרת — כל Controller מחזיר DTO.
/// </summary>
public class MappingProfile : Profile
{
    public MappingProfile()
    {
        // ===== BrideTask → TaskDto =====
        CreateMap<BrideTask, TaskDto>()
            .ForMember(d => d.PreferredPartOfDay,
                o => o.MapFrom(s => s.PreferredPartOfDay.ToString()))
            .ForMember(d => d.Status,
                o => o.MapFrom(s => s.Status.ToString()));

        // ===== Appointment → AppointmentDto =====
        // שדות הסלוט מגיעים דרך navigation property. אם הסלוט לא נטען —
        // הערכים יישארו ברירת מחדל; BookingService טוען אותו לפני המיפוי.
        CreateMap<Appointment, AppointmentDto>()
            .ForMember(d => d.StartTimeUtc,
                o => o.MapFrom(s => s.Slot != null ? s.Slot.StartTimeUtc : default))
            .ForMember(d => d.EndTimeUtc,
                o => o.MapFrom(s => s.Slot != null ? s.Slot.EndTimeUtc : default))
            .ForMember(d => d.VendorName,
                o => o.MapFrom(s => s.Slot != null && s.Slot.Vendor != null
                    ? s.Slot.Vendor.Name
                    : string.Empty));

        // ===== Reminder → ReminderDto =====
        CreateMap<Reminder, ReminderDto>();

        // ===== Vendor → VendorDto =====
        CreateMap<Vendor, VendorDto>()
            .ForMember(d => d.CategoryName,
                o => o.MapFrom(s => s.Category != null ? s.Category.Name : string.Empty))
            .ForMember(d => d.Tags,
                o => o.MapFrom(s => s.Tags.Select(t => t.Name).ToList()));
    }
}
