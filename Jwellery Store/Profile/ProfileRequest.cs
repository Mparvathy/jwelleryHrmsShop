namespace Jwellery_Store.Profile
{
    public class ProfileRequest
    {
        public string Type { get; set; } = string.Empty;
        public int Ver { get; set; } = 1;
        public string JwtToken { get; set; } = string.Empty;

        // Update Profile fields
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string? Address { get; set; }

        // Change Password fields
        public string CurrentPassword { get; set; } = string.Empty;
        public string NewPassword { get; set; } = string.Empty;
    }
}
