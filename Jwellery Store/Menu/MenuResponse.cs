namespace Jwellery_Store.Menu
{
    public class MenuResponse
    {
        public string JwtToken { get; set; } = string.Empty;
        public MenuData Data { get; set; } = new();
    }

    public class MenuData
    {
        public string Status { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public List<SidebarMainMenuItem> Sidebar { get; set; } = new();
        public List<MainMenuItem> MainMenus { get; set; } = new();
        public List<SubMenuItem> SubMenus { get; set; } = new();
        public List<RoleMenuAccessRow> AccessMatrix { get; set; } = new();
    }

    public class MainMenuItem
    {
        public int Id { get; set; }
        public string MenuName { get; set; } = string.Empty;
        public string Icon { get; set; } = "grid";
        public string? Route { get; set; }
        public int DisplayOrder { get; set; }
        public bool IsActive { get; set; }
    }

    public class SubMenuItem
    {
        public int Id { get; set; }
        public int MainMenuId { get; set; }
        public string MainMenuName { get; set; } = string.Empty;
        public string SubMenuName { get; set; } = string.Empty;
        public string Icon { get; set; } = "circle";
        public string Route { get; set; } = string.Empty;
        public int DisplayOrder { get; set; }
        public bool IsActive { get; set; }
    }

    public class SidebarMainMenuItem
    {
        public int Id { get; set; }
        public string MenuName { get; set; } = string.Empty;
        public string Icon { get; set; } = "grid";
        public string? Route { get; set; }
        public int DisplayOrder { get; set; }
        public bool CanView { get; set; }
        public bool CanCreate { get; set; }
        public bool CanEdit { get; set; }
        public bool CanDelete { get; set; }
        public List<SidebarSubMenuItem> SubMenus { get; set; } = new();
    }

    public class SidebarSubMenuItem
    {
        public int Id { get; set; }
        public string SubMenuName { get; set; } = string.Empty;
        public string Icon { get; set; } = "circle";
        public string Route { get; set; } = string.Empty;
        public int DisplayOrder { get; set; }
        public bool CanView { get; set; }
        public bool CanCreate { get; set; }
        public bool CanEdit { get; set; }
        public bool CanDelete { get; set; }
    }

    public class RoleMenuAccessRow
    {
        public int MainMenuId { get; set; }
        public string MainMenuName { get; set; } = string.Empty;
        public int? SubMenuId { get; set; }
        public string? SubMenuName { get; set; }
        public string? Route { get; set; }
        public bool CanView { get; set; }
        public bool CanCreate { get; set; }
        public bool CanEdit { get; set; }
        public bool CanDelete { get; set; }
    }
}
