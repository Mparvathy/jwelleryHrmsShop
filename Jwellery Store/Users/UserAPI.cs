using Jwellery_Store.Data;
using Jwellery_Store.Models;
using Jwellery_Store.Services;
using Npgsql;

namespace Jwellery_Store.Users
{
    public class UserAPI
    {
        private readonly DbConnectionFactory _db;
        private readonly PasswordService _passwords;
        private readonly TokenService _tokenService;
        private readonly ILogger<UserAPI> _logger;

        public UserAPI(
            DbConnectionFactory db,
            PasswordService passwords,
            TokenService tokenService,
            ILogger<UserAPI> logger)
        {
            _db = db;
            _passwords = passwords;
            _tokenService = tokenService;
            _logger = logger;
        }

        private (IResult? Error, TokenUserClaims? Claims) ValidateRequest(UserRequest? request, string expectedType, bool adminOnly = true)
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

        public async Task<IResult> GetAllUsers(UserRequest request)
        {
            var (error, _) = ValidateRequest(request, "AllUsersRequest", adminOnly: true);
            if (error != null) return error;

            try
            {
                await using var conn = await _db.OpenConnectionAsync();
                const string sql = @"
                    SELECT u.id, u.full_name, u.email, u.phone, u.address, u.role_id, r.role_name, u.is_active, u.created_at_utc
                    FROM users u
                    INNER JOIN roles r ON r.id = u.role_id
                    ORDER BY u.id DESC;";

                var users = new List<UserItem>();
                await using var cmd = new NpgsqlCommand(sql, conn);
                await using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                {
                    users.Add(MapUser(r));
                }

                return Results.Ok(new UserResponse
                {
                    JwtToken = request.JwtToken,
                    Data = new UserData
                    {
                        Status = "Successful",
                        Message = "Users loaded",
                        Users = users
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "GetAllUsers failed");
                return Results.Problem(title: "Internal Server Error", detail: "Could not load users.");
            }
        }

        public async Task<IResult> GetStaffEmployees(UserRequest request)
        {
            var (error, _) = ValidateRequest(request, "StaffEmployeesRequest", adminOnly: false);
            if (error != null) return error;

            try
            {
                await using var conn = await _db.OpenConnectionAsync();
                const string sql = @"
                    SELECT u.id, u.full_name, u.email, u.phone, u.address, u.role_id, r.role_name, u.is_active, u.created_at_utc
                    FROM users u
                    INNER JOIN roles r ON r.id = u.role_id
                    WHERE LOWER(r.role_name) = 'staff'
                    ORDER BY u.id DESC;";

                var users = new List<UserItem>();
                await using var cmd = new NpgsqlCommand(sql, conn);
                await using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                {
                    users.Add(MapUser(r));
                }

                return Results.Ok(new UserResponse
                {
                    JwtToken = request.JwtToken,
                    Data = new UserData
                    {
                        Status = "Successful",
                        Message = "Staff employees loaded",
                        Users = users
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "GetStaffEmployees failed");
                return Results.Problem(title: "Internal Server Error", detail: "Could not load staff employees.");
            }
        }

        public async Task<IResult> AddUser(UserRequest request)
        {
            var (error, _) = ValidateRequest(request, "AddUserRequest", adminOnly: true);
            if (error != null) return error;

            if (string.IsNullOrWhiteSpace(request.FullName) ||
                string.IsNullOrWhiteSpace(request.Email) ||
                string.IsNullOrWhiteSpace(request.Phone) ||
                string.IsNullOrWhiteSpace(request.Password))
            {
                return Results.BadRequest(new { Status = "Failed", Message = "FullName, Email, Phone, and Password are required" });
            }

            if (request.Password.Length < 6)
                return Results.BadRequest(new { Status = "Failed", Message = "Password must be at least 6 characters" });

            if (request.RoleId <= 0)
                return Results.BadRequest(new { Status = "Failed", Message = "Valid RoleId is required" });

            try
            {
                await using var conn = await _db.OpenConnectionAsync();

                const string checkEmail = "SELECT EXISTS (SELECT 1 FROM users WHERE LOWER(email) = LOWER(@email));";
                await using (var chk = new NpgsqlCommand(checkEmail, conn))
                {
                    chk.Parameters.AddWithValue("@email", request.Email.Trim());
                    if ((bool)(await chk.ExecuteScalarAsync() ?? false))
                        return Results.BadRequest(new { Status = "Failed", Message = "Email already exists" });
                }

                const string roleSql = "SELECT role_name FROM roles WHERE id = @rid AND is_active = TRUE LIMIT 1;";
                string? roleName;
                await using (var rCmd = new NpgsqlCommand(roleSql, conn))
                {
                    rCmd.Parameters.AddWithValue("@rid", request.RoleId);
                    roleName = (await rCmd.ExecuteScalarAsync())?.ToString();
                }

                if (string.IsNullOrWhiteSpace(roleName))
                    return Results.BadRequest(new { Status = "Failed", Message = "Role not found in roles master table" });

                string hash = _passwords.HashPassword(request.Password);
                const string insertSql = @"
                    INSERT INTO users (full_name, email, phone, address, password_hash, role_id, is_active, created_at_utc)
                    VALUES (@full_name, @email, @phone, @address, @password_hash, @role_id, TRUE, NOW())
                    RETURNING id;";

                await using var cmd = new NpgsqlCommand(insertSql, conn);
                cmd.Parameters.AddWithValue("@full_name", request.FullName.Trim());
                cmd.Parameters.AddWithValue("@email", request.Email.Trim().ToLowerInvariant());
                cmd.Parameters.AddWithValue("@phone", request.Phone.Trim());
                cmd.Parameters.AddWithValue("@address", string.IsNullOrWhiteSpace(request.Address) ? DBNull.Value : request.Address.Trim());
                cmd.Parameters.AddWithValue("@password_hash", hash);
                cmd.Parameters.AddWithValue("@role_id", request.RoleId);
                await cmd.ExecuteScalarAsync();

                return Results.Ok(new UserResponse
                {
                    JwtToken = request.JwtToken,
                    Data = new UserData
                    {
                        Status = "Successful",
                        Message = $"{roleName} account created successfully"
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AddUser failed");
                return Results.Problem(title: "Internal Server Error", detail: "Could not create user.");
            }
        }

        public async Task<IResult> ToggleUserStatus(UserRequest request)
        {
            var (error, _) = ValidateRequest(request, "ToggleUserStatusRequest", adminOnly: true);
            if (error != null) return error;

            if (request.UserId <= 0)
                return Results.BadRequest(new { Status = "Failed", Message = "Valid UserId is required" });

            try
            {
                await using var conn = await _db.OpenConnectionAsync();
                const string sql = "UPDATE users SET is_active = NOT is_active WHERE id = @id;";
                await using var cmd = new NpgsqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@id", request.UserId);
                await cmd.ExecuteNonQueryAsync();

                return Results.Ok(new UserResponse
                {
                    JwtToken = request.JwtToken,
                    Data = new UserData
                    {
                        Status = "Successful",
                        Message = "User status updated"
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "ToggleUserStatus failed");
                return Results.Problem(title: "Internal Server Error", detail: "Could not update user status.");
            }
        }

        public async Task<IResult> GetAllRoles(UserRequest request)
        {
            var (error, _) = ValidateRequest(request, "AllRolesRequest", adminOnly: false);
            if (error != null) return error;

            try
            {
                await using var conn = await _db.OpenConnectionAsync();
                const string sql = "SELECT id, role_name, description, is_active FROM roles WHERE is_active = TRUE ORDER BY id;";
                var roles = new List<RoleItem>();
                await using var cmd = new NpgsqlCommand(sql, conn);
                await using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                {
                    roles.Add(new RoleItem
                    {
                        Id = r.GetInt32(0),
                        RoleName = r.GetString(1),
                        Description = r.IsDBNull(2) ? null : r.GetString(2),
                        IsActive = r.GetBoolean(3)
                    });
                }

                return Results.Ok(new UserResponse
                {
                    JwtToken = request.JwtToken,
                    Data = new UserData
                    {
                        Status = "Successful",
                        Message = "Roles loaded",
                        Roles = roles
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "GetAllRoles failed");
                return Results.Problem(title: "Internal Server Error", detail: "Could not load roles.");
            }
        }

        public async Task<IResult> AddRole(UserRequest request)
        {
            var (error, _) = ValidateRequest(request, "AddRoleRequest", adminOnly: true);
            if (error != null) return error;

            if (string.IsNullOrWhiteSpace(request.RoleName))
                return Results.BadRequest(new { Status = "Failed", Message = "RoleName is required" });

            try
            {
                await using var conn = await _db.OpenConnectionAsync();
                const string sql = @"
                    INSERT INTO roles (role_name, description, is_active)
                    VALUES (@name, @desc, TRUE)
                    RETURNING id;";
                await using var cmd = new NpgsqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@name", request.RoleName.Trim());
                cmd.Parameters.AddWithValue("@desc", string.IsNullOrWhiteSpace(request.Description) ? DBNull.Value : request.Description.Trim());
                await cmd.ExecuteScalarAsync();

                return Results.Ok(new UserResponse
                {
                    JwtToken = request.JwtToken,
                    Data = new UserData
                    {
                        Status = "Successful",
                        Message = $"Role '{request.RoleName.Trim()}' created"
                    }
                });
            }
            catch (PostgresException ex) when (ex.SqlState == "23505")
            {
                return Results.BadRequest(new { Status = "Failed", Message = "Role already exists" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AddRole failed");
                return Results.Problem(title: "Internal Server Error", detail: "Could not create role.");
            }
        }

        private static UserItem MapUser(NpgsqlDataReader r) => new()
        {
            Id = r.GetInt32(0),
            FullName = r.GetString(1),
            Email = r.GetString(2),
            Phone = r.GetString(3),
            Address = r.IsDBNull(4) ? null : r.GetString(4),
            RoleId = r.GetInt32(5),
            Role = r.GetString(6),
            IsActive = r.GetBoolean(7),
            CreatedAtUtc = r.GetDateTime(8)
        };
    }
}
