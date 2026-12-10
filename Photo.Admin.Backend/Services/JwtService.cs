using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Photo.Admin.Backend.Configuration;
using Photo.Admin.Backend.Interface;
using Photo.Admin.Backend.Models;

namespace Photo.Admin.Backend.Services
{
    public class JwtService : IJwtService
    {
        private readonly JwtSettings _jwtSettings;

        public JwtService(IOptions<JwtSettings> jwtSettings)
        {
            _jwtSettings = jwtSettings.Value;
        }

        /// <summary>Claim holding the account's <see cref="User.SessionVersion"/> when the token was issued.</summary>
        public const string SessionVersionClaim = "sv";

        public int ExpiryMinutes => _jwtSettings.ExpiryMinutes;

        public string GenerateToken(User user)
        {
            var key = Encoding.UTF8.GetBytes(_jwtSettings.Secret);
            if (key.Length < 32)
                throw new InvalidOperationException("JWT Secret must be at least 32 bytes.");

            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, user.Id),
                new(ClaimTypes.Email, user.Email),
                new(ClaimTypes.Name, user.FullName),
                new(ClaimTypes.Role, user.Role),
                new(SessionVersionClaim, user.SessionVersion.ToString(System.Globalization.CultureInfo.InvariantCulture))
            };
            if (user.JuryNumber.HasValue)
                claims.Add(new Claim("juryNumber", user.JuryNumber.Value.ToString()));

            var descriptor = new SecurityTokenDescriptor
            {
                Subject = new ClaimsIdentity(claims),
                Expires = DateTime.UtcNow.AddMinutes(_jwtSettings.ExpiryMinutes),
                Issuer = _jwtSettings.Issuers.FirstOrDefault() ?? "Photo.Admin.Backend",
                Audience = _jwtSettings.Audiences.FirstOrDefault() ?? "Photo.Admin.Frontend",
                SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256Signature)
            };

            var handler = new JwtSecurityTokenHandler();
            return handler.WriteToken(handler.CreateToken(descriptor));
        }
    }
}
