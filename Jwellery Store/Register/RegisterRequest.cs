namespace Jwellery_Store.Register
{
    public class RegisterRequest
    {
        public string Type { get; set; } = "RegisterRequest";
        public int Ver { get; set; } = 1;
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string? Address { get; set; }
        public string Password { get; set; } = string.Empty;
    }
}
