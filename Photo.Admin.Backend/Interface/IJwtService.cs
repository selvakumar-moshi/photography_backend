using Photo.Admin.Backend.Models;

namespace Photo.Admin.Backend.Interface
{
    public interface IJwtService
    {
        string GenerateToken(User user);
        int ExpiryMinutes { get; }
    }
}
