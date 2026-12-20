using Jwellery_Store.Data;
using Jwellery_Store.Login;
using Jwellery_Store.Menu;
using Jwellery_Store.Profile;
using Jwellery_Store.Register;
using Jwellery_Store.Services;
using Jwellery_Store.Users;
using Microsoft.AspNetCore.Mvc;

namespace Jwellery_Store
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            builder.Services.AddCors(options =>
            {
                options.AddPolicy("AllowFrontend", policy =>
                {
                    policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
                });
            });

            builder.Services.AddAuthorization();
            builder.Services.AddEndpointsApiExplorer();
            builder.Services.AddSwaggerGen();

            builder.Services.AddSingleton<DbConnectionFactory>();
            builder.Services.AddSingleton<PasswordService>();
            builder.Services.AddSingleton<TokenService>();
            builder.Services.AddSingleton<JwtCacheService>();

            builder.Services.AddScoped<LoginAPI>();
            builder.Services.AddScoped<RegisterAPI>();
            builder.Services.AddScoped<ProfileAPI>();
            builder.Services.AddScoped<UserAPI>();
            builder.Services.AddScoped<MenuAPI>();

            var app = builder.Build();
            app.UseForwardedHeaders();

            app.Use(async (context, next) =>
            {
                var logger = context.RequestServices.GetRequiredService<ILogger<Program>>();
                var sw = System.Diagnostics.Stopwatch.StartNew();
                logger.LogInformation("HTTP {Method} {Path} started", context.Request.Method, context.Request.Path);
                try
                {
                    await next();
                    sw.Stop();
                    logger.LogInformation(
                        "HTTP {Method} {Path} responded {StatusCode} in {ElapsedMs}ms",
                        context.Request.Method,
                        context.Request.Path,
                        context.Response.StatusCode,
                        sw.ElapsedMilliseconds);
                }
                catch (Exception ex)
                {
                    sw.Stop();
                    logger.LogError(
                        ex,
                        "HTTP {Method} {Path} threw unhandled exception after {ElapsedMs}ms",
                        context.Request.Method,
                        context.Request.Path,
                        sw.ElapsedMilliseconds);
                    throw;
                }
            });

            app.UseCors("AllowFrontend");

            app.UseSwagger();
            app.UseSwaggerUI(c =>
            {
                c.SwaggerEndpoint("/swagger/v1/swagger.json", "Jwellery Store API V1");
                c.RoutePrefix = "swagger";
            });

            app.UseAuthorization();

            app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();

            app.MapPost("/login", async ([FromBody] LoginRequest request, LoginAPI api) => await api.Login(request)).WithName("Login");
            app.MapPost("/me", async ([FromBody] MeRequest request, LoginAPI api) => await api.GetMe(request)).WithName("GetMe");
            app.MapPost("/register", async ([FromBody] RegisterRequest request, RegisterAPI api) => await api.RegisterCustomer(request)).WithName("Register");

            app.MapPost("/api/user/profile", async ([FromBody] ProfileRequest request, ProfileAPI api) => await api.GetProfile(request)).WithName("GetProfile");
            app.MapPost("/api/user/update-profile", async ([FromBody] ProfileRequest request, ProfileAPI api) => await api.UpdateProfile(request)).WithName("UpdateProfile");
            app.MapPost("/api/user/change-password", async ([FromBody] ProfileRequest request, ProfileAPI api) => await api.ChangePassword(request)).WithName("ChangePassword");

            app.MapPost("/api/users/all", async ([FromBody] UserRequest request, UserAPI api) => await api.GetAllUsers(request)).WithName("AllUsers");
            app.MapPost("/api/users/staff", async ([FromBody] UserRequest request, UserAPI api) => await api.GetStaffEmployees(request)).WithName("StaffEmployees");
            app.MapPost("/api/users/add", async ([FromBody] UserRequest request, UserAPI api) => await api.AddUser(request)).WithName("AddUser");
            app.MapPost("/api/users/toggle-status", async ([FromBody] UserRequest request, UserAPI api) => await api.ToggleUserStatus(request)).WithName("ToggleUserStatus");
            app.MapPost("/api/roles/all", async ([FromBody] UserRequest request, UserAPI api) => await api.GetAllRoles(request)).WithName("AllRoles");
            app.MapPost("/api/roles/add", async ([FromBody] UserRequest request, UserAPI api) => await api.AddRole(request)).WithName("AddRole");

            app.MapPost("/api/menus/my-sidebar", async ([FromBody] MenuRequest request, MenuAPI api) => await api.GetMySidebar(request)).WithName("MySidebar");
            app.MapPost("/api/menus/main/all", async ([FromBody] MenuRequest request, MenuAPI api) => await api.GetAllMainMenus(request)).WithName("AllMainMenus");
            app.MapPost("/api/menus/main/add", async ([FromBody] MenuRequest request, MenuAPI api) => await api.AddMainMenu(request)).WithName("AddMainMenu");
            app.MapPost("/api/menus/main/update", async ([FromBody] MenuRequest request, MenuAPI api) => await api.UpdateMainMenu(request)).WithName("UpdateMainMenu");
            app.MapPost("/api/menus/main/delete", async ([FromBody] MenuRequest request, MenuAPI api) => await api.DeleteMainMenu(request)).WithName("DeleteMainMenu");
            app.MapPost("/api/menus/sub/all", async ([FromBody] MenuRequest request, MenuAPI api) => await api.GetAllSubMenus(request)).WithName("AllSubMenus");
            app.MapPost("/api/menus/sub/add", async ([FromBody] MenuRequest request, MenuAPI api) => await api.AddSubMenu(request)).WithName("AddSubMenu");
            app.MapPost("/api/menus/sub/update", async ([FromBody] MenuRequest request, MenuAPI api) => await api.UpdateSubMenu(request)).WithName("UpdateSubMenu");
            app.MapPost("/api/menus/sub/delete", async ([FromBody] MenuRequest request, MenuAPI api) => await api.DeleteSubMenu(request)).WithName("DeleteSubMenu");
            app.MapPost("/api/menus/role-access/get", async ([FromBody] MenuRequest request, MenuAPI api) => await api.GetRoleMenuAccess(request)).WithName("GetRoleMenuAccess");
            app.MapPost("/api/menus/role-access/save", async ([FromBody] MenuRequest request, MenuAPI api) => await api.SaveRoleMenuAccess(request)).WithName("SaveRoleMenuAccess");

            app.Run();
        }
    }
}
