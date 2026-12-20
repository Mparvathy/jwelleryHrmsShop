namespace Jwellery_Store.Users
{
    public class UserRequest
    {
        public string Type { get; set; } = string.Empty;
        public int Ver { get; set; } = 1;
        public string JwtToken { get; set; } = string.Empty;

        // Optional fields depending on endpoint
        public int UserId { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string? Address { get; set; }
        public string Password { get; set; } = string.Empty;
        public int RoleId { get; set; }
        public string RoleName { get; set; } = string.Empty;
        public string? Description { get; set; }
    }
}
