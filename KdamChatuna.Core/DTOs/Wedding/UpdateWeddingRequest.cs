using System.ComponentModel.DataAnnotations;

namespace KdamChatuna.Core.DTOs.Wedding;

public class UpdateWeddingRequest
{
    [Required]
    public DateOnly EngagementDate { get; set; }

    [Required]
    public DateOnly WeddingDate { get; set; }
}
