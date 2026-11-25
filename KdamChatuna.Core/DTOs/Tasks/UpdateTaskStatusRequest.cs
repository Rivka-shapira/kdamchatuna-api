using System.ComponentModel.DataAnnotations;

namespace KdamChatuna.Core.DTOs.Tasks;

/// <summary>מחליף את ה-int הגולמי ב-PATCH /api/tasks/{id}/status.</summary>
public class UpdateTaskStatusRequest
{
    /// <summary>1=Pending, 2=InProgress, 3=Completed, 4=Cancelled</summary>
    [Range(1, 4)]
    public int Status { get; set; }
}
