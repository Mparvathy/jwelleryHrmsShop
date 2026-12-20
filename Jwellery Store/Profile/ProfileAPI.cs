using System.Net.Mail;
using Jwellery_Store.Data;
using Jwellery_Store.Services;
using Npgsql;

namespace Jwellery_Store.Profile
{
    public class ProfileAPI
    {
        private readonly DbConnectionFactory _db;
        private readonly PasswordService _passwords;
        private readonly TokenService _tokenService;
        private readonly JwtCacheService _jwtCache;
        private readonly ILogger<ProfileAPI> _logger;

        public ProfileAPI(
            DbConnectionFactory db,
            PasswordService passwords,
            TokenService tokenService,
            JwtCacheService jwtCache,
            ILogger<ProfileAPI> logger)
        {
            _db = db;
            _passwords = passwords;
            _tokenService = tokenService;
            _jwtCache = jwtCache;
            _logger = logger;
        }

        private (IResult? Error, TokenUserClaims? Claims) ValidateRequest(ProfileRequest? request, string expectedType)
        {
            if (request == null)
                return (Results.BadRequest(new { Status = "Failed", Message = "Request cannot be empty" }), null);

            if (request.Type != expectedType || request.Ver != 1)
                return (Results.BadRequest(new { Status = "Failed", Message = "Invalid request type or version" }), null);

            var claims = _tokenService.ValidateToken(request.JwtToken);
            if (claims == null)
                return (Results.Json(new { Status = "Failed", Message = "Invalid or expired JWT token" }, statusCode: StatusCodes.Status401Unauthorized), null);

            return (null, claims);
        }

        // 1. GET PROFILE
        public async Task<IResult> GetProfile(ProfileRequest request)
        {
            var (error, claims) = ValidateRequest(request, "UserProfileRequest");
            if (error != null) return error;

            try
            {
                await using var conn = await _db.OpenConnectionAsync();
                const string sql = @"
                    SELECT u.id, u.full_name, u.email, u.phone, u.address,
                           u.role_id, r.role_name, u.is_active, u.created_at_utc
                    FROM users u
                    INNER JOIN roles r ON r.id = u.role_id
                    WHERE u.id = @id AND u.is_active = TRUE
                    LIMIT 1;";

                await using var cmd = new NpgsqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@id", claims!.UserId);
                await using var r = await cmd.ExecuteReaderAsync();

                if (!await r.ReadAsync())
                    return Results.NotFound(new { Status = "Failed", Message = "User not found" });

                var profile = new UserProfileDto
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

                _logger.LogInformation("GetProfile succeeded for UserId={UserId}", profile.Id);

                return Results.Ok(new ProfileResponse
                {
                    JwtToken = request.JwtToken,
                    Data = new ProfileResponseData
                    {
                        Status = "Successful",
                        Message = "Profile retrieved successfully",
                        Profile = profile
                    }
                });
            }
            catch (PostgresException ex)
            {
                _logger.LogError(ex, "GetProfile PostgresException [{SqlState}]", ex.SqlState);
                return Results.Problem(title: "Database Error", detail: "Unable to retrieve profile.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "GetProfile failed");
                return Results.Problem(title: "Internal Server Error", detail: "Unable to retrieve profile.");
            }
        }

        // 2. UPDATE PROFILE
        public async Task<IResult> UpdateProfile(ProfileRequest request)
        {
            var (error, claims) = ValidateRequest(request, "UpdateProfileRequest");
            if (error != null) return error;

            if (string.IsNullOrWhiteSpace(request.FullName) ||
                string.IsNullOrWhiteSpace(request.Email) ||
                string.IsNullOrWhiteSpace(request.Phone))
            {
                return Results.BadRequest(new { Status = "Failed", Message = "FullName, Email, and Phone are required" });
            }

            string fullName = request.FullName.Trim();
            string email = request.Email.Trim().ToLowerInvariant();
            string phone = request.Phone.Trim();
            string? address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim();

            if (fullName.Length > 120 || email.Length > 150 || phone.Length > 30)
                return Results.BadRequest(new { Status = "Failed", Message = "One or more fields exceed allowed length" });

            try
            {
                var mail = new MailAddress(email);
                if (!string.Equals(mail.Address, email, StringComparison.OrdinalIgnoreCase))
                    return Results.BadRequest(new { Status = "Failed", Message = "Invalid email address" });
            }
            catch (FormatException)
            {
                return Results.BadRequest(new { Status = "Failed", Message = "Invalid email address" });
            }

            try
            {
                await using var conn = await _db.OpenConnectionAsync();

                const string dupSql = "SELECT EXISTS (SELECT 1 FROM users WHERE LOWER(email) = LOWER(@email) AND id <> @id);";
                await using (var dupCmd = new NpgsqlCommand(dupSql, conn))
                {
                    dupCmd.Parameters.AddWithValue("@email", email);
                    dupCmd.Parameters.AddWithValue("@id", claims!.UserId);
                    if ((bool)(await dupCmd.ExecuteScalarAsync() ?? false))
                        return Results.BadRequest(new { Status = "Failed", Message = "Email is already used by another account" });
                }

                const string updateSql = @"
                    UPDATE users
                    SET full_name = @full_name, email = @email, phone = @phone, address = @address
                    WHERE id = @id AND is_active = TRUE;";

                await using (var cmd = new NpgsqlCommand(updateSql, conn))
                {
                    cmd.Parameters.AddWithValue("@full_name", fullName);
                    cmd.Parameters.AddWithValue("@email", email);
                    cmd.Parameters.AddWithValue("@phone", phone);
                    cmd.Parameters.AddWithValue("@address", (object?)address ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@id", claims!.UserId);

                    int rows = await cmd.ExecuteNonQueryAsync();
                    if (rows == 0)
                        return Results.NotFound(new { Status = "Failed", Message = "User not found" });
                }

                // Refresh JWT token with updated FullName & Email
                var newToken = _tokenService.GenerateToken(claims!.UserId, fullName, email, claims.RoleId, claims.Role);
                _jwtCache.SetToken(newToken);

                _logger.LogInformation("UpdateProfile succeeded for UserId={UserId}", claims.UserId);

                return Results.Ok(new ProfileResponse
                {
                    JwtToken = newToken,
                    Data = new ProfileResponseData
                    {
                        Status = "Successful",
                        Message = "Profile updated successfully",
                        Profile = new UserProfileDto
                        {
                            Id = claims.UserId,
                            FullName = fullName,
                            Email = email,
                            Phone = phone,
                            Address = address,
                            RoleId = claims.RoleId,
                            Role = claims.Role,
                            IsActive = true
                        }
                    }
                });
            }
            catch (PostgresException ex) when (ex.SqlState == "23505")
            {
                return Results.BadRequest(new { Status = "Failed", Message = "Email is already used by another account" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "UpdateProfile failed for UserId={UserId}", claims!.UserId);
                return Results.Problem(title: "Internal Server Error", detail: "Profile update failed. Please try again.");
            }
        }

        // 3. CHANGE PASSWORD
        public async Task<IResult> ChangePassword(ProfileRequest request)
        {
            var (error, claims) = ValidateRequest(request, "ChangePasswordRequest");
            if (error != null) return error;

            if (string.IsNullOrWhiteSpace(request.CurrentPassword) ||
                string.IsNullOrWhiteSpace(request.NewPassword))
            {
                return Results.BadRequest(new { Status = "Failed", Message = "Current password and new password are required" });
            }

            if (request.NewPassword.Length < 6)
                return Results.BadRequest(new { Status = "Failed", Message = "New password must be at least 6 characters" });

            try
            {
                await using var conn = await _db.OpenConnectionAsync();

                const string selectSql = "SELECT password_hash FROM users WHERE id = @id AND is_active = TRUE LIMIT 1;";
                await using var selCmd = new NpgsqlCommand(selectSql, conn);
                selCmd.Parameters.AddWithValue("@id", claims!.UserId);
                var existingObj = await selCmd.ExecuteScalarAsync();

                if (existingObj == null || existingObj == DBNull.Value)
                    return Results.NotFound(new { Status = "Failed", Message = "User not found" });

                string oldHash = existingObj.ToString()!;

                if (!_passwords.VerifyPassword(request.CurrentPassword, oldHash))
                    return Results.BadRequest(new { Status = "Failed", Message = "Current password is incorrect" });

                if (_passwords.VerifyPassword(request.NewPassword, oldHash))
                    return Results.BadRequest(new { Status = "Failed", Message = "New password must be different from current password" });

                string newHash = _passwords.HashPassword(request.NewPassword);

                const string updateSql = "UPDATE users SET password_hash = @newHash WHERE id = @id AND password_hash = @oldHash AND is_active = TRUE;";
                await using var updCmd = new NpgsqlCommand(updateSql, conn);
                updCmd.Parameters.AddWithValue("@newHash", newHash);
                updCmd.Parameters.AddWithValue("@oldHash", oldHash);
                updCmd.Parameters.AddWithValue("@id", claims.UserId);

                int rows = await updCmd.ExecuteNonQueryAsync();
                if (rows == 0)
                    return Results.Conflict(new { Status = "Failed", Message = "Password was modified concurrently. Please retry." });

                var newToken = _tokenService.GenerateToken(claims.UserId, claims.FullName, claims.Email, claims.RoleId, claims.Role);
                _jwtCache.SetToken(newToken);

                _logger.LogInformation("ChangePassword succeeded for UserId={UserId}", claims.UserId);

                return Results.Ok(new ProfileResponse
                {
                    JwtToken = newToken,
                    Data = new ProfileResponseData
                    {
                        Status = "Successful",
                        Message = "Password changed successfully"
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "ChangePassword failed for UserId={UserId}", claims!.UserId);
                return Results.Problem(title: "Internal Server Error", detail: "Password change failed. Please try again.");
            }
        }
    }
}
