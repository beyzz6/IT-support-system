using System.ComponentModel.DataAnnotations;

namespace ITSupportAPI.DTOs
{
    public class RegisterDto
    {
        [Required, StringLength(120)]
        public string FullName { get; set; } = string.Empty;

        [Required, EmailAddress, StringLength(254)]
        public string Email { get; set; } = string.Empty;

        [Required, StringLength(72, MinimumLength = 12)]
        public string Password { get; set; } = string.Empty;
    }
}
