namespace Jwellery_Store.Register
{
    public class RegisterResponse
    {
        public string JwtToken { get; set; } = string.Empty;
        public RegisterData Data { get; set; } = new();
    }

    public class RegisterData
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
