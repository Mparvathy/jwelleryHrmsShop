namespace Jwellery_Store.Users
{
    public class UserResponse
    {
        public string JwtToken { get; set; } = string.Empty;
        public UserData Data { get; set; } = new();
    }

    public class UserData
    {
        public string Status { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public List<UserItem> Users { get; set; } = new();
        public List<RoleItem> Roles { get; set; } = new();
    }

    public class UserItem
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

    public class RoleItem
    {
        public int Id { get; set; }
        public string RoleName { get; set; } = string.Empty;
        public string? Description { get; set; }
        public bool IsActive { get; set; }
    }
}
