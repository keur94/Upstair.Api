using System.ComponentModel.DataAnnotations;

namespace Upstair.Api.DTOs
{
    public class RefreshRequest
    {
        [Required]
        public string RefreshToken { get; set; } = null!;
    }
}