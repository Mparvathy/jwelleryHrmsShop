namespace Jwellery_Store.Menu
{
    public class MenuRequest
    {
        public string Type { get; set; } = string.Empty;
        public int Ver { get; set; } = 1;
        public string JwtToken { get; set; } = string.Empty;

        // Main / Sub Menu fields
        public int Id { get; set; }
        public int MainMenuId { get; set; }
        public string MenuName { get; set; } = string.Empty;
        public string SubMenuName { get; set; } = string.Empty;
        public string Icon { get; set; } = "grid";
        public string? Route { get; set; }
        public int DisplayOrder { get; set; } = 1;
        public bool IsActive { get; set; } = true;

        // Role Menu Access fields
        public int RoleId { get; set; }
        public List<RoleMenuAccessInput> AccessItems { get; set; } = new();
    }

    public class RoleMenuAccessInput
    {
        public int MainMenuId { get; set; }
        public int? SubMenuId { get; set; }
        public bool CanView { get; set; }
        public bool CanCreate { get; set; }
        public bool CanEdit { get; set; }
        public bool CanDelete { get; set; }
    }
}
