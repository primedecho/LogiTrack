using System.ComponentModel.DataAnnotations;

namespace LogiTrack.Api.Dtos;

public class RegisterRequest
{
    [Required]
    [StringLength(32, MinimumLength = 3)]
    [RegularExpression(@"^[A-Za-z0-9._-]+$", ErrorMessage = "Username may contain letters, digits, '.', '_' or '-'.")]
    public string Username { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [StringLength(100, MinimumLength = 12)]
    public string Password { get; set; } = string.Empty;
}
