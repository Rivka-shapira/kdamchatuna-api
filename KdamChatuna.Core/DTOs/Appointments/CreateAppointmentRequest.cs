using System.ComponentModel.DataAnnotations;

namespace KdamChatuna.Core.DTOs.Appointments;

public class CreateAppointmentRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "מזהה סלוט חייב להיות חיובי")]
    public int SlotId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "מזהה משימה חייב להיות חיובי")]
    public int BrideTaskId { get; set; }
}
