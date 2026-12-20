namespace Jwellery_Store.Login
{
    public class LoginRequest
    {
        public string Type { get; set; } = "LoginRequest";
        public int Ver { get; set; } = 1;
        public string Email { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string? Portal { get; set; } // "staff", "customer", or null
    }

    public class MeRequest
    {
        public string Type { get; set; } = "MeRequest";
        public int Ver { get; set; } = 1;
        public string JwtToken { get; set; } = string.Empty;
    }
}
