namespace Jwellery_Store.Profile
{
    public class ProfileResponse
    {
        public string JwtToken { get; set; } = string.Empty;
        public ProfileResponseData Data { get; set; } = new();
    }

    public class ProfileResponseData
    {
        public string Status { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public UserProfileDto? Profile { get; set; }
    }

    public class UserProfileDto
    {
        public int Id { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string? Address { get; set; }
        public int RoleId { get; set; }
        public string Role { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public DateTime CreatedAtUtc { get; set; }
    }
}
