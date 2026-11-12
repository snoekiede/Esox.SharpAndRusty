using Esox.SharpAndRusty.Samples.LibraryAPI.Models.Base;

namespace Esox.SharpAndRusty.Samples.LibraryAPI.Users
{
    public record User:BaseModel
    {
        public string Name { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;

    }
}
