using System.Collections.Generic;

namespace Photo.Admin.Backend.Configuration
{
    public class JwtSettings
    {
        public string Secret { get; set; } = string.Empty;
        public List<string> Issuers { get; set; } = new List<string>();
        public List<string> Audiences { get; set; } = new List<string>();
        public int ExpiryMinutes { get; set; } = 480;

        // For backward compatibility
        public string Issuer { get; set; } = string.Empty;
        public string Audience { get; set; } = string.Empty;
    }
}