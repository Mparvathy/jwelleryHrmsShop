namespace Jwellery_Store.Login
{
    public class LoginResponse
    {
        public string JwtToken { get; set; } = string.Empty;
        public LoginData Data { get; set; } = new();
    }

    public class LoginData
    {
        public string Status { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public int Id { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string? Address { get; set; }
        public int RoleId { get; set; }
        public string Role { get; set; } = string.Empty;
    }
}
