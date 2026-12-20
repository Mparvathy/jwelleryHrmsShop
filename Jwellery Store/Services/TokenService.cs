using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Jwellery_Store.Services
{
    public class TokenUserClaims
    {
        public int UserId { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public int RoleId { get; set; }
        public string Role { get; set; } = string.Empty;
    }

    public class TokenService
    {
        private readonly byte[] _secretKey;
        private readonly string _issuer;
        private readonly string _audience;
        private readonly int _expiryHours;

        public TokenService(IConfiguration configuration)
        {
            var secret = configuration["Jwt:Secret"]
                ?? configuration["JWT_SECRET"]
                ?? throw new InvalidOperationException("Jwt:Secret is missing in appsettings.json.");

            _secretKey = Encoding.UTF8.GetBytes(secret);
            _issuer = configuration["Jwt:Issuer"] ?? "JwelleryStoreAPI";
            _audience = configuration["Jwt:Audience"] ?? "JwelleryStoreApp";
            _expiryHours = int.TryParse(configuration["Jwt:ExpiryHours"], out var h) ? h : 24;
        }

        public string GenerateToken(int userId, string fullName, string email, int roleId, string role)
        {
            var now = DateTime.UtcNow;
            var exp = now.AddHours(_expiryHours);

            var header = Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(new { alg = "HS256", typ = "JWT" }));
            var payload = Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(new
            {
                sub = userId.ToString(),
                name = fullName,
                email,
                roleId,
                role,
                jti = Guid.NewGuid().ToString(),
                iss = _issuer,
                aud = _audience,
                iat = new DateTimeOffset(now).ToUnixTimeSeconds(),
                exp = new DateTimeOffset(exp).ToUnixTimeSeconds()
            }));

            var signature = ComputeSignature($"{header}.{payload}");
            return $"{header}.{payload}.{signature}";
        }

        public TokenUserClaims? ValidateToken(string? token)
        {
            if (string.IsNullOrWhiteSpace(token)) return null;

            var parts = token.Trim().Split('.');
            if (parts.Length != 3) return null;

            var expectedSig = ComputeSignature($"{parts[0]}.{parts[1]}");
            if (!CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(parts[2]),
                    Encoding.UTF8.GetBytes(expectedSig)))
                return null;

            try
            {
                var payloadBytes = Base64UrlDecode(parts[1]);
                using var doc = JsonDocument.Parse(payloadBytes);
                var root = doc.RootElement;

                if (!root.TryGetProperty("exp", out var expProp)) return null;
                if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() > expProp.GetInt64()) return null;

                return new TokenUserClaims
                {
                    UserId = int.Parse(root.GetProperty("sub").GetString() ?? "0"),
                    FullName = root.GetProperty("name").GetString() ?? string.Empty,
                    Email = root.GetProperty("email").GetString() ?? string.Empty,
                    RoleId = root.GetProperty("roleId").GetInt32(),
                    Role = root.GetProperty("role").GetString() ?? string.Empty
                };
            }
            catch
            {
                return null;
            }
        }

        private string ComputeSignature(string data)
        {
            using var hmac = new HMACSHA256(_secretKey);
            return Base64UrlEncode(hmac.ComputeHash(Encoding.UTF8.GetBytes(data)));
        }

        private static string Base64UrlEncode(byte[] bytes) =>
            Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        private static byte[] Base64UrlDecode(string input)
        {
            var padded = input.Replace('-', '+').Replace('_', '/');
            padded = (padded.Length % 4) switch
            {
                2 => padded + "==",
                3 => padded + "=",
                _ => padded
            };
            return Convert.FromBase64String(padded);
        }
    }
}
