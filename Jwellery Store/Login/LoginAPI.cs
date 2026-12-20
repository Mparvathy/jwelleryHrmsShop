using Jwellery_Store.Data;
using Jwellery_Store.Models;
using Jwellery_Store.Services;
using Npgsql;

namespace Jwellery_Store.Login
{
    public class LoginAPI
    {
        private readonly DbConnectionFactory _db;
        private readonly PasswordService _passwords;
        private readonly TokenService _tokenService;
        private readonly JwtCacheService _jwtCache;
        private readonly ILogger<LoginAPI> _logger;

        public LoginAPI(
            DbConnectionFactory db,
            PasswordService passwords,
            TokenService tokenService,
            JwtCacheService jwtCache,
            ILogger<LoginAPI> logger)
        {
            _db = db;
            _passwords = passwords;
            _tokenService = tokenService;
            _jwtCache = jwtCache;
            _logger = logger;
        }

        public async Task<IResult> Login(LoginRequest request)
        {
            if (request == null)
            {
                _logger.LogWarning("Login failed: Request is null");
                return Results.BadRequest(new { Status = "Failed", Message = "Request cannot be empty" });
            }

            if (request.Type != "LoginRequest" || request.Ver != 1)
            {
                _logger.LogWarning("Login failed: Invalid Type={Type} or Ver={Ver}", request.Type, request.Ver);
                return Results.BadRequest(new { Status = "Failed", Message = "Invalid request type or version" });
            }

            if (string.IsNullOrWhiteSpace(request.Email))
                return Results.BadRequest(new { Status = "Failed", Message = "Email is required" });

            if (string.IsNullOrWhiteSpace(request.Password))
                return Results.BadRequest(new { Status = "Failed", Message = "Password is required" });

            try
            {
                await using var conn = await _db.OpenConnectionAsync();
                const string sql = @"
                    SELECT u.id, u.full_name, u.email, u.phone, u.address, u.password_hash,
                           u.role_id, r.role_name, u.is_active
                    FROM users u
                    INNER JOIN roles r ON r.id = u.role_id
                    WHERE LOWER(u.email) = LOWER(@email)
                    LIMIT 1;";

                await using var cmd = new NpgsqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@email", request.Email.Trim());
                await using var reader = await cmd.ExecuteReaderAsync();

                if (!await reader.ReadAsync())
                {
                    _logger.LogWarning("Login failed: User not found for Email={Email}", request.Email.Trim());
                    return Results.NotFound(new { Status = "Failed", Message = "User not found" });
                }

                int userId = reader.GetInt32(0);
                string fullName = reader.GetString(1);
                string email = reader.GetString(2);
                string phone = reader.GetString(3);
                string? address = reader.IsDBNull(4) ? null : reader.GetString(4);
                string storedHash = reader.GetString(5);
                int roleId = reader.GetInt32(6);
                string role = reader.GetString(7);
                bool isActive = reader.GetBoolean(8);

                if (!_passwords.VerifyPassword(request.Password, storedHash))
                {
                    _logger.LogWarning("Login failed: Invalid password for Email={Email}", email);
                    return Results.Json(new { Status = "Failed", Message = "Invalid password" }, statusCode: StatusCodes.Status401Unauthorized);
                }

                if (!isActive)
                {
                    _logger.LogWarning("Login blocked: Account disabled for Email={Email}", email);
                    return Results.Json(new { Status = "Failed", Message = "Your account is disabled." }, statusCode: StatusCodes.Status403Forbidden);
                }

                if (string.Equals(request.Portal, "staff", StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(role, AppRoles.Customer, StringComparison.OrdinalIgnoreCase))
                {
                    return Results.Json(
                        new { Status = "Failed", Message = "Customer accounts cannot sign in to the Staff / Admin portal." },
                        statusCode: StatusCodes.Status403Forbidden);
                }

                if (string.Equals(request.Portal, "customer", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(role, AppRoles.Customer, StringComparison.OrdinalIgnoreCase))
                {
                    return Results.Json(
                        new { Status = "Failed", Message = $"{role} accounts should sign in via the Staff / Admin portal." },
                        statusCode: StatusCodes.Status403Forbidden);
                }

                // Generate JWT token right after successful login
                var jwtToken = _tokenService.GenerateToken(userId, fullName, email, roleId, role);
                _jwtCache.SetToken(jwtToken);

                _logger.LogInformation("Login succeeded for Email={Email}, Role={Role}", email, role);

                return Results.Ok(new LoginResponse
                {
                    JwtToken = jwtToken,
                    Data = new LoginData
                    {
                        Status = "Successful",
                        Message = "Login successful",
                        Id = userId,
                        FullName = fullName,
                        Email = email,
                        Phone = phone,
                        Address = address,
                        RoleId = roleId,
                        Role = role
                    }
                });
            }
            catch (PostgresException ex)
            {
                _logger.LogError(ex, "Login PostgresException [{SqlState}] for Email={Email}", ex.SqlState, request.Email);
                return Results.Problem(title: "Database Error", detail: "Login failed. Please try again.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Login failed for Email={Email}", request.Email);
                return Results.Problem(title: "Internal Server Error", detail: "Login failed. Please try again.");
            }
        }

        public async Task<IResult> GetMe(MeRequest request)
        {
            if (request == null || request.Type != "MeRequest" || request.Ver != 1)
                return Results.BadRequest(new { Status = "Failed", Message = "Invalid request type or version" });

            var claims = _tokenService.ValidateToken(request.JwtToken);
            if (claims == null)
                return Results.Json(new { Status = "Failed", Message = "Invalid or expired JWT token" }, statusCode: StatusCodes.Status401Unauthorized);

            try
            {
                await using var conn = await _db.OpenConnectionAsync();
                const string sql = @"
                    SELECT u.id, u.full_name, u.email, u.phone, u.address, u.role_id, r.role_name, u.is_active
                    FROM users u
                    INNER JOIN roles r ON r.id = u.role_id
                    WHERE u.id = @id
                    LIMIT 1;";

                await using var cmd = new NpgsqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@id", claims.UserId);
                await using var reader = await cmd.ExecuteReaderAsync();

                if (!await reader.ReadAsync() || !reader.GetBoolean(7))
                    return Results.Json(new { Status = "Failed", Message = "Account not found or disabled" }, statusCode: StatusCodes.Status401Unauthorized);

                return Results.Ok(new LoginResponse
                {
                    JwtToken = request.JwtToken,
                    Data = new LoginData
                    {
                        Status = "Successful",
                        Message = "Profile loaded",
                        Id = reader.GetInt32(0),
                        FullName = reader.GetString(1),
                        Email = reader.GetString(2),
                        Phone = reader.GetString(3),
                        Address = reader.IsDBNull(4) ? null : reader.GetString(4),
                        RoleId = reader.GetInt32(5),
                        Role = reader.GetString(6)
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "GetMe failed");
                return Results.Problem(title: "Internal Server Error", detail: "Could not load user profile.");
            }
        }
    }
}
