using System.ComponentModel.DataAnnotations;

namespace KdamChatuna.Core.DTOs.Auth;

public class RegisterRequest
{
    [Required, MinLength(2), MaxLength(100)]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress, MaxLength(200)]
    public string Email { get; set; } = string.Empty;

    [Required, MinLength(6)]
    public string Password { get; set; } = string.Empty;

    [Range(1, 3)]
    public int Role { get; set; }
}