using System.ComponentModel.DataAnnotations;

namespace Esox.SharpAndRusty.Samples.LibraryAPI.Users
{
    public sealed record UpdateUserRequest
    {
        [Required]
        [StringLength(255, MinimumLength = 1)]
        public string Name { get; init; } = string.Empty;
        [Required]
        [StringLength(255, MinimumLength = 1)]
        [EmailAddress]
        public string Email { get; init; } = string.Empty;
    }
}
