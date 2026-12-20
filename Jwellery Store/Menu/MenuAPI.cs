using Jwellery_Store.Data;
using Jwellery_Store.Models;
using Jwellery_Store.Services;
using Npgsql;

namespace Jwellery_Store.Menu
{
    public class MenuAPI
    {
        private readonly DbConnectionFactory _db;
        private readonly TokenService _tokenService;
        private readonly ILogger<MenuAPI> _logger;

        public MenuAPI(DbConnectionFactory db, TokenService tokenService, ILogger<MenuAPI> logger)
        {
            _db = db;
            _tokenService = tokenService;
            _logger = logger;
        }

        private (IResult? Error, TokenUserClaims? Claims) ValidateRequest(MenuRequest? request, string expectedType, bool adminOnly = true)
        {
            if (request == null)
                return (Results.BadRequest(new { Status = "Failed", Message = "Request cannot be empty" }), null);

            if (request.Type != expectedType || request.Ver != 1)
                return (Results.BadRequest(new { Status = "Failed", Message = "Invalid request type or version" }), null);

            var claims = _tokenService.ValidateToken(request.JwtToken);
            if (claims == null)
                return (Results.Json(new { Status = "Failed", Message = "Invalid or expired JWT token" }, statusCode: StatusCodes.Status401Unauthorized), null);

            if (adminOnly && !string.Equals(claims.Role, AppRoles.Admin, StringComparison.OrdinalIgnoreCase))
                return (Results.Json(new { Status = "Failed", Message = "Only an Admin can perform this action" }, statusCode: StatusCodes.Status403Forbidden), null);

            return (null, claims);
        }

        public async Task<IResult> GetMySidebar(MenuRequest request)
        {
            var (error, claims) = ValidateRequest(request, "SidebarRequest", adminOnly: false);
            if (error != null) return error;

            try
            {
                var result = new Dictionary<int, SidebarMainMenuItem>();
                await using var conn = await _db.OpenConnectionAsync();

                const string mainSql = @"
                    SELECT m.id, m.menu_name, m.icon, m.route, m.display_order,
                           a.can_view, a.can_create, a.can_edit, a.can_delete
                    FROM role_menu_access a
                    INNER JOIN main_menus m ON m.id = a.main_menu_id
                    WHERE a.role_id = @role_id
                      AND a.sub_menu_id IS NULL
                      AND a.can_view = TRUE
                      AND m.is_active = TRUE
                    ORDER BY m.display_order, m.id;";

                await using (var cmd = new NpgsqlCommand(mainSql, conn))
                {
                    cmd.Parameters.AddWithValue("@role_id", claims!.RoleId);
                    await using var r = await cmd.ExecuteReaderAsync();
                    while (await r.ReadAsync())
                    {
                        var id = r.GetInt32(0);
                        result[id] = new SidebarMainMenuItem
                        {
                            Id = id,
                            MenuName = r.GetString(1),
                            Icon = r.GetString(2),
                            Route = r.IsDBNull(3) ? null : r.GetString(3),
                            DisplayOrder = r.GetInt32(4),
                            CanView = r.GetBoolean(5),
                            CanCreate = r.GetBoolean(6),
                            CanEdit = r.GetBoolean(7),
                            CanDelete = r.GetBoolean(8)
                        };
                    }
                }

                const string subSql = @"
                    SELECT m.id, m.menu_name, m.icon, m.route, m.display_order,
                           s.id, s.sub_menu_name, s.icon, s.route, s.display_order,
                           a.can_view, a.can_create, a.can_edit, a.can_delete
                    FROM role_menu_access a
                    INNER JOIN sub_menus s ON s.id = a.sub_menu_id
                    INNER JOIN main_menus m ON m.id = s.main_menu_id
                    WHERE a.role_id = @role_id
                      AND a.can_view = TRUE
                      AND m.is_active = TRUE
                      AND s.is_active = TRUE
                    ORDER BY m.display_order, m.id, s.display_order, s.id;";

                await using (var cmd = new NpgsqlCommand(subSql, conn))
                {
                    cmd.Parameters.AddWithValue("@role_id", claims!.RoleId);
                    await using var r = await cmd.ExecuteReaderAsync();
                    while (await r.ReadAsync())
                    {
                        var mainId = r.GetInt32(0);
                        if (!result.TryGetValue(mainId, out var main))
                        {
                            main = new SidebarMainMenuItem
                            {
                                Id = mainId,
                                MenuName = r.GetString(1),
                                Icon = r.GetString(2),
                                Route = r.IsDBNull(3) ? null : r.GetString(3),
                                DisplayOrder = r.GetInt32(4),
                                CanView = true
                            };
                            result[mainId] = main;
                        }

                        main.SubMenus.Add(new SidebarSubMenuItem
                        {
                            Id = r.GetInt32(5),
                            SubMenuName = r.GetString(6),
                            Icon = r.GetString(7),
                            Route = r.GetString(8),
                            DisplayOrder = r.GetInt32(9),
                            CanView = r.GetBoolean(10),
                            CanCreate = r.GetBoolean(11),
                            CanEdit = r.GetBoolean(12),
                            CanDelete = r.GetBoolean(13)
                        });
                    }
                }

                return Results.Ok(new MenuResponse
                {
                    JwtToken = request.JwtToken,
                    Data = new MenuData
                    {
                        Status = "Successful",
                        Message = "Sidebar loaded",
                        Sidebar = result.Values.OrderBy(m => m.DisplayOrder).ThenBy(m => m.Id).ToList()
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "GetMySidebar failed");
                return Results.Problem(title: "Internal Server Error", detail: "Could not load sidebar.");
            }
        }

        public async Task<IResult> GetAllMainMenus(MenuRequest request)
        {
            var (error, _) = ValidateRequest(request, "AllMainMenusRequest", adminOnly: true);
            if (error != null) return error;

            try
            {
                var list = new List<MainMenuItem>();
                await using var conn = await _db.OpenConnectionAsync();
                const string sql = "SELECT id, menu_name, icon, route, display_order, is_active FROM main_menus ORDER BY display_order, id;";
                await using var cmd = new NpgsqlCommand(sql, conn);
                await using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                {
                    list.Add(new MainMenuItem
                    {
                        Id = r.GetInt32(0),
                        MenuName = r.GetString(1),
                        Icon = r.GetString(2),
                        Route = r.IsDBNull(3) ? null : r.GetString(3),
                        DisplayOrder = r.GetInt32(4),
                        IsActive = r.GetBoolean(5)
                    });
                }

                return Results.Ok(new MenuResponse
                {
                    JwtToken = request.JwtToken,
                    Data = new MenuData { Status = "Successful", Message = "Main menus loaded", MainMenus = list }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "GetAllMainMenus failed");
                return Results.Problem(title: "Internal Server Error", detail: "Could not load main menus.");
            }
        }

        public async Task<IResult> AddMainMenu(MenuRequest request)
        {
            var (error, _) = ValidateRequest(request, "AddMainMenuRequest", adminOnly: true);
            if (error != null) return error;

            if (string.IsNullOrWhiteSpace(request.MenuName))
                return Results.BadRequest(new { Status = "Failed", Message = "MenuName is required" });

            try
            {
                await using var conn = await _db.OpenConnectionAsync();
                const string sql = @"
                    INSERT INTO main_menus (menu_name, icon, route, display_order, is_active)
                    VALUES (@name, @icon, @route, @order, @active)
                    RETURNING id;";
                await using var cmd = new NpgsqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@name", request.MenuName.Trim());
                cmd.Parameters.AddWithValue("@icon", string.IsNullOrWhiteSpace(request.Icon) ? "grid" : request.Icon.Trim());
                cmd.Parameters.AddWithValue("@route", string.IsNullOrWhiteSpace(request.Route) ? DBNull.Value : request.Route.Trim());
                cmd.Parameters.AddWithValue("@order", request.DisplayOrder);
                cmd.Parameters.AddWithValue("@active", request.IsActive);
                await cmd.ExecuteScalarAsync();

                return Results.Ok(new MenuResponse
                {
                    JwtToken = request.JwtToken,
                    Data = new MenuData { Status = "Successful", Message = "Main menu created" }
                });
            }
            catch (PostgresException ex) when (ex.SqlState == "23505")
            {
                return Results.BadRequest(new { Status = "Failed", Message = "Main menu already exists" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AddMainMenu failed");
                return Results.Problem(title: "Internal Server Error", detail: "Could not create main menu.");
            }
        }

        public async Task<IResult> UpdateMainMenu(MenuRequest request)
        {
            var (error, _) = ValidateRequest(request, "UpdateMainMenuRequest", adminOnly: true);
            if (error != null) return error;

            if (request.Id <= 0 || string.IsNullOrWhiteSpace(request.MenuName))
                return Results.BadRequest(new { Status = "Failed", Message = "Valid Id and MenuName are required" });

            try
            {
                await using var conn = await _db.OpenConnectionAsync();
                const string sql = @"
                    UPDATE main_menus
                    SET menu_name = @name, icon = @icon, route = @route, display_order = @order, is_active = @active
                    WHERE id = @id;";
                await using var cmd = new NpgsqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@id", request.Id);
                cmd.Parameters.AddWithValue("@name", request.MenuName.Trim());
                cmd.Parameters.AddWithValue("@icon", string.IsNullOrWhiteSpace(request.Icon) ? "grid" : request.Icon.Trim());
                cmd.Parameters.AddWithValue("@route", string.IsNullOrWhiteSpace(request.Route) ? DBNull.Value : request.Route.Trim());
                cmd.Parameters.AddWithValue("@order", request.DisplayOrder);
                cmd.Parameters.AddWithValue("@active", request.IsActive);
                await cmd.ExecuteNonQueryAsync();

                return Results.Ok(new MenuResponse
                {
                    JwtToken = request.JwtToken,
                    Data = new MenuData { Status = "Successful", Message = "Main menu updated" }
                });
            }
            catch (PostgresException ex) when (ex.SqlState == "23505")
            {
                return Results.BadRequest(new { Status = "Failed", Message = "Main menu name already exists" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "UpdateMainMenu failed");
                return Results.Problem(title: "Internal Server Error", detail: "Could not update main menu.");
            }
        }

        public async Task<IResult> DeleteMainMenu(MenuRequest request)
        {
            var (error, _) = ValidateRequest(request, "DeleteMainMenuRequest", adminOnly: true);
            if (error != null) return error;

            try
            {
                await using var conn = await _db.OpenConnectionAsync();
                const string sql = "DELETE FROM main_menus WHERE id = @id;";
                await using var cmd = new NpgsqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@id", request.Id);
                await cmd.ExecuteNonQueryAsync();

                return Results.Ok(new MenuResponse
                {
                    JwtToken = request.JwtToken,
                    Data = new MenuData { Status = "Successful", Message = "Main menu deleted" }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "DeleteMainMenu failed");
                return Results.Problem(title: "Internal Server Error", detail: "Could not delete main menu.");
            }
        }

        public async Task<IResult> GetAllSubMenus(MenuRequest request)
        {
            var (error, _) = ValidateRequest(request, "AllSubMenusRequest", adminOnly: true);
            if (error != null) return error;

            try
            {
                var list = new List<SubMenuItem>();
                await using var conn = await _db.OpenConnectionAsync();
                const string sql = @"
                    SELECT s.id, s.main_menu_id, m.menu_name, s.sub_menu_name, s.icon, s.route, s.display_order, s.is_active
                    FROM sub_menus s
                    INNER JOIN main_menus m ON m.id = s.main_menu_id
                    ORDER BY m.display_order, s.display_order, s.id;";
                await using var cmd = new NpgsqlCommand(sql, conn);
                await using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                {
                    list.Add(new SubMenuItem
                    {
                        Id = r.GetInt32(0),
                        MainMenuId = r.GetInt32(1),
                        MainMenuName = r.GetString(2),
                        SubMenuName = r.GetString(3),
                        Icon = r.GetString(4),
                        Route = r.GetString(5),
                        DisplayOrder = r.GetInt32(6),
                        IsActive = r.GetBoolean(7)
                    });
                }

                return Results.Ok(new MenuResponse
                {
                    JwtToken = request.JwtToken,
                    Data = new MenuData { Status = "Successful", Message = "Sub menus loaded", SubMenus = list }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "GetAllSubMenus failed");
                return Results.Problem(title: "Internal Server Error", detail: "Could not load sub menus.");
            }
        }

        public async Task<IResult> AddSubMenu(MenuRequest request)
        {
            var (error, _) = ValidateRequest(request, "AddSubMenuRequest", adminOnly: true);
            if (error != null) return error;

            if (request.MainMenuId <= 0 || string.IsNullOrWhiteSpace(request.SubMenuName) || string.IsNullOrWhiteSpace(request.Route))
                return Results.BadRequest(new { Status = "Failed", Message = "MainMenuId, SubMenuName, and Route are required" });

            try
            {
                await using var conn = await _db.OpenConnectionAsync();
                const string sql = @"
                    INSERT INTO sub_menus (main_menu_id, sub_menu_name, icon, route, display_order, is_active)
                    VALUES (@main_id, @name, @icon, @route, @order, @active)
                    RETURNING id;";
                await using var cmd = new NpgsqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@main_id", request.MainMenuId);
                cmd.Parameters.AddWithValue("@name", request.SubMenuName.Trim());
                cmd.Parameters.AddWithValue("@icon", string.IsNullOrWhiteSpace(request.Icon) ? "circle" : request.Icon.Trim());
                cmd.Parameters.AddWithValue("@route", request.Route.Trim());
                cmd.Parameters.AddWithValue("@order", request.DisplayOrder);
                cmd.Parameters.AddWithValue("@active", request.IsActive);
                await cmd.ExecuteScalarAsync();

                return Results.Ok(new MenuResponse
                {
                    JwtToken = request.JwtToken,
                    Data = new MenuData { Status = "Successful", Message = "Sub menu created" }
                });
            }
            catch (PostgresException ex) when (ex.SqlState == "23505")
            {
                return Results.BadRequest(new { Status = "Failed", Message = "Sub menu name or route already exists" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AddSubMenu failed");
                return Results.Problem(title: "Internal Server Error", detail: "Could not create sub menu.");
            }
        }

        public async Task<IResult> UpdateSubMenu(MenuRequest request)
        {
            var (error, _) = ValidateRequest(request, "UpdateSubMenuRequest", adminOnly: true);
            if (error != null) return error;

            if (request.Id <= 0 || request.MainMenuId <= 0 || string.IsNullOrWhiteSpace(request.SubMenuName) || string.IsNullOrWhiteSpace(request.Route))
                return Results.BadRequest(new { Status = "Failed", Message = "Valid Id, MainMenuId, SubMenuName, and Route are required" });

            try
            {
                await using var conn = await _db.OpenConnectionAsync();
                const string sql = @"
                    UPDATE sub_menus
                    SET main_menu_id = @main_id, sub_menu_name = @name, icon = @icon,
                        route = @route, display_order = @order, is_active = @active
                    WHERE id = @id;";
                await using var cmd = new NpgsqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@id", request.Id);
                cmd.Parameters.AddWithValue("@main_id", request.MainMenuId);
                cmd.Parameters.AddWithValue("@name", request.SubMenuName.Trim());
                cmd.Parameters.AddWithValue("@icon", string.IsNullOrWhiteSpace(request.Icon) ? "circle" : request.Icon.Trim());
                cmd.Parameters.AddWithValue("@route", request.Route.Trim());
                cmd.Parameters.AddWithValue("@order", request.DisplayOrder);
                cmd.Parameters.AddWithValue("@active", request.IsActive);
                await cmd.ExecuteNonQueryAsync();

                return Results.Ok(new MenuResponse
                {
                    JwtToken = request.JwtToken,
                    Data = new MenuData { Status = "Successful", Message = "Sub menu updated" }
                });
            }
            catch (PostgresException ex) when (ex.SqlState == "23505")
            {
                return Results.BadRequest(new { Status = "Failed", Message = "Sub menu name or route already exists" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "UpdateSubMenu failed");
                return Results.Problem(title: "Internal Server Error", detail: "Could not update sub menu.");
            }
        }

        public async Task<IResult> DeleteSubMenu(MenuRequest request)
        {
            var (error, _) = ValidateRequest(request, "DeleteSubMenuRequest", adminOnly: true);
            if (error != null) return error;

            try
            {
                await using var conn = await _db.OpenConnectionAsync();
                const string sql = "DELETE FROM sub_menus WHERE id = @id;";
                await using var cmd = new NpgsqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@id", request.Id);
                await cmd.ExecuteNonQueryAsync();

                return Results.Ok(new MenuResponse
                {
                    JwtToken = request.JwtToken,
                    Data = new MenuData { Status = "Successful", Message = "Sub menu deleted" }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "DeleteSubMenu failed");
                return Results.Problem(title: "Internal Server Error", detail: "Could not delete sub menu.");
            }
        }

        public async Task<IResult> GetRoleMenuAccess(MenuRequest request)
        {
            var (error, _) = ValidateRequest(request, "GetRoleAccessRequest", adminOnly: true);
            if (error != null) return error;

            if (request.RoleId <= 0)
                return Results.BadRequest(new { Status = "Failed", Message = "Valid RoleId is required" });

            try
            {
                var list = new List<RoleMenuAccessRow>();
                await using var conn = await _db.OpenConnectionAsync();

                const string directSql = @"
                    SELECT m.id, m.menu_name, m.route,
                           COALESCE(a.can_view, FALSE), COALESCE(a.can_create, FALSE),
                           COALESCE(a.can_edit, FALSE), COALESCE(a.can_delete, FALSE),
                           m.display_order
                    FROM main_menus m
                    LEFT JOIN role_menu_access a
                           ON a.main_menu_id = m.id AND a.sub_menu_id IS NULL AND a.role_id = @role_id
                    WHERE m.is_active = TRUE
                      AND m.route IS NOT NULL AND m.route <> ''
                      AND NOT EXISTS (SELECT 1 FROM sub_menus s WHERE s.main_menu_id = m.id AND s.is_active = TRUE)
                    ORDER BY m.display_order, m.id;";

                var ordered = new List<(int MainOrder, int MainId, int SubOrder, RoleMenuAccessRow Row)>();

                await using (var cmd = new NpgsqlCommand(directSql, conn))
                {
                    cmd.Parameters.AddWithValue("@role_id", request.RoleId);
                    await using var r = await cmd.ExecuteReaderAsync();
                    while (await r.ReadAsync())
                    {
                        var row = new RoleMenuAccessRow
                        {
                            MainMenuId = r.GetInt32(0),
                            MainMenuName = r.GetString(1),
                            SubMenuId = null,
                            SubMenuName = null,
                            Route = r.GetString(2),
                            CanView = r.GetBoolean(3),
                            CanCreate = r.GetBoolean(4),
                            CanEdit = r.GetBoolean(5),
                            CanDelete = r.GetBoolean(6)
                        };
                        ordered.Add((r.GetInt32(7), row.MainMenuId, 0, row));
                    }
                }

                const string subSql = @"
                    SELECT m.id, m.menu_name, s.id, s.sub_menu_name, s.route,
                           COALESCE(a.can_view, FALSE), COALESCE(a.can_create, FALSE),
                           COALESCE(a.can_edit, FALSE), COALESCE(a.can_delete, FALSE),
                           m.display_order, s.display_order
                    FROM sub_menus s
                    INNER JOIN main_menus m ON m.id = s.main_menu_id
                    LEFT JOIN role_menu_access a
                           ON a.main_menu_id = m.id AND a.sub_menu_id = s.id AND a.role_id = @role_id
                    WHERE m.is_active = TRUE AND s.is_active = TRUE
                    ORDER BY m.display_order, m.id, s.display_order, s.id;";

                await using (var cmd = new NpgsqlCommand(subSql, conn))
                {
                    cmd.Parameters.AddWithValue("@role_id", request.RoleId);
                    await using var r = await cmd.ExecuteReaderAsync();
                    while (await r.ReadAsync())
                    {
                        var row = new RoleMenuAccessRow
                        {
                            MainMenuId = r.GetInt32(0),
                            MainMenuName = r.GetString(1),
                            SubMenuId = r.GetInt32(2),
                            SubMenuName = r.GetString(3),
                            Route = r.GetString(4),
                            CanView = r.GetBoolean(5),
                            CanCreate = r.GetBoolean(6),
                            CanEdit = r.GetBoolean(7),
                            CanDelete = r.GetBoolean(8)
                        };
                        ordered.Add((r.GetInt32(9), row.MainMenuId, r.GetInt32(10), row));
                    }
                }

                list = ordered
                    .OrderBy(x => x.MainOrder)
                    .ThenBy(x => x.MainId)
                    .ThenBy(x => x.SubOrder)
                    .Select(x => x.Row)
                    .ToList();

                return Results.Ok(new MenuResponse
                {
                    JwtToken = request.JwtToken,
                    Data = new MenuData { Status = "Successful", Message = "Role access loaded", AccessMatrix = list }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "GetRoleMenuAccess failed");
                return Results.Problem(title: "Internal Server Error", detail: "Could not load role menu access.");
            }
        }

        public async Task<IResult> SaveRoleMenuAccess(MenuRequest request)
        {
            var (error, _) = ValidateRequest(request, "SaveRoleAccessRequest", adminOnly: true);
            if (error != null) return error;

            if (request.RoleId <= 0)
                return Results.BadRequest(new { Status = "Failed", Message = "Valid RoleId is required" });

            try
            {
                await using var conn = await _db.OpenConnectionAsync();
                await using var tx = await conn.BeginTransactionAsync();

                try
                {
                    await using (var del = new NpgsqlCommand("DELETE FROM role_menu_access WHERE role_id = @role_id;", conn, tx))
                    {
                        del.Parameters.AddWithValue("@role_id", request.RoleId);
                        await del.ExecuteNonQueryAsync();
                    }

                    foreach (var item in request.AccessItems.Where(i => i.CanView || i.CanCreate || i.CanEdit || i.CanDelete))
                    {
                        const string insSql = @"
                            INSERT INTO role_menu_access
                                (role_id, main_menu_id, sub_menu_id, can_view, can_create, can_edit, can_delete)
                            VALUES
                                (@role_id, @main_id, @sub_id, @view, @create, @edit, @delete);";

                        await using var ins = new NpgsqlCommand(insSql, conn, tx);
                        ins.Parameters.AddWithValue("@role_id", request.RoleId);
                        ins.Parameters.AddWithValue("@main_id", item.MainMenuId);
                        ins.Parameters.AddWithValue("@sub_id", (object?)item.SubMenuId ?? DBNull.Value);
                        ins.Parameters.AddWithValue("@view", item.CanView);
                        ins.Parameters.AddWithValue("@create", item.CanCreate);
                        ins.Parameters.AddWithValue("@edit", item.CanEdit);
                        ins.Parameters.AddWithValue("@delete", item.CanDelete);
                        await ins.ExecuteNonQueryAsync();
                    }

                    await tx.CommitAsync();
                }
                catch
                {
                    await tx.RollbackAsync();
                    throw;
                }

                return Results.Ok(new MenuResponse
                {
                    JwtToken = request.JwtToken,
                    Data = new MenuData { Status = "Successful", Message = "Role menu access permissions saved" }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SaveRoleMenuAccess failed");
                return Results.Problem(title: "Internal Server Error", detail: "Could not save role menu access.");
            }
        }
    }
}
