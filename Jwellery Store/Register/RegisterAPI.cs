using Jwellery_Store.Data;
using Jwellery_Store.Models;
using Jwellery_Store.Services;
using Npgsql;

namespace Jwellery_Store.Register
{
    public class RegisterAPI
    {
        private readonly DbConnectionFactory _db;
        private readonly PasswordService _passwords;
        private readonly TokenService _tokenService;
        private readonly JwtCacheService _jwtCache;
        private readonly ILogger<RegisterAPI> _logger;

        public RegisterAPI(
            DbConnectionFactory db,
            PasswordService passwords,
            TokenService tokenService,
            JwtCacheService jwtCache,
            ILogger<RegisterAPI> logger)
        {
            _db = db;
            _passwords = passwords;
            _tokenService = tokenService;
            _jwtCache = jwtCache;
            _logger = logger;
        }

        public async Task<IResult> RegisterCustomer(RegisterRequest request)
        {
            if (request == null)
                return Results.BadRequest(new { Status = "Failed", Message = "Request cannot be empty" });

            if (request.Type != "RegisterRequest" || request.Ver != 1)
                return Results.BadRequest(new { Status = "Failed", Message = "Invalid request type or version" });

            if (string.IsNullOrWhiteSpace(request.FullName) ||
                string.IsNullOrWhiteSpace(request.Email) ||
                string.IsNullOrWhiteSpace(request.Phone) ||
                string.IsNullOrWhiteSpace(request.Password))
            {
                return Results.BadRequest(new { Status = "Failed", Message = "FullName, Email, Phone, and Password are required" });
            }

            if (request.Password.Length < 6)
                return Results.BadRequest(new { Status = "Failed", Message = "Password must be at least 6 characters" });

            string fullName = request.FullName.Trim();
            string email = request.Email.Trim().ToLowerInvariant();
            string phone = request.Phone.Trim();
            string? address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim();

            try
            {
                await using var conn = await _db.OpenConnectionAsync();

                const string emailSql = "SELECT EXISTS (SELECT 1 FROM users WHERE LOWER(email) = LOWER(@email));";
                await using (var emailCmd = new NpgsqlCommand(emailSql, conn))
                {
                    emailCmd.Parameters.AddWithValue("@email", email);
                    if ((bool)(await emailCmd.ExecuteScalarAsync() ?? false))
                        return Results.BadRequest(new { Status = "Failed", Message = "Email already exists" });
                }

                // Lookup Customer role_id from Role Master table
                int customerRoleId;
                const string roleSql = "SELECT id FROM roles WHERE LOWER(role_name) = LOWER(@role) AND is_active = TRUE LIMIT 1;";
                await using (var roleCmd = new NpgsqlCommand(roleSql, conn))
                {
                    roleCmd.Parameters.AddWithValue("@role", AppRoles.Customer);
                    var roleObj = await roleCmd.ExecuteScalarAsync();
                    if (roleObj == null)
                        return Results.Problem(title: "Configuration Error", detail: "Customer role missing in roles master table.");
                    customerRoleId = Convert.ToInt32(roleObj);
                }

                string passwordHash = _passwords.HashPassword(request.Password);

                const string insertSql = @"
                    INSERT INTO users (full_name, email, phone, address, password_hash, role_id, is_active, created_at_utc)
                    VALUES (@full_name, @email, @phone, @address, @password_hash, @role_id, TRUE, NOW())
                    RETURNING id;";

                int newUserId;
                await using (var cmd = new NpgsqlCommand(insertSql, conn))
                {
                    cmd.Parameters.AddWithValue("@full_name", fullName);
                    cmd.Parameters.AddWithValue("@email", email);
                    cmd.Parameters.AddWithValue("@phone", phone);
                    cmd.Parameters.AddWithValue("@address", (object?)address ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@password_hash", passwordHash);
                    cmd.Parameters.AddWithValue("@role_id", customerRoleId);
                    newUserId = Convert.ToInt32(await cmd.ExecuteScalarAsync());
                }

                var jwtToken = _tokenService.GenerateToken(newUserId, fullName, email, customerRoleId, AppRoles.Customer);
                _jwtCache.SetToken(jwtToken);

                _logger.LogInformation("Customer registered: Email={Email}, Id={Id}", email, newUserId);

                return Results.Ok(new RegisterResponse
                {
                    JwtToken = jwtToken,
                    Data = new RegisterData
                    {
                        Status = "Successful",
                        Message = "Registration successful",
                        Id = newUserId,
                        FullName = fullName,
                        Email = email,
                        Phone = phone,
                        Address = address,
                        RoleId = customerRoleId,
                        Role = AppRoles.Customer
                    }
                });
            }
            catch (PostgresException ex) when (ex.SqlState == "23505")
            {
                return Results.BadRequest(new { Status = "Failed", Message = "Email already exists" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Register failed for Email={Email}", email);
                return Results.Problem(title: "Internal Server Error", detail: "Registration failed. Please try again.");
            }
        }
    }
}
