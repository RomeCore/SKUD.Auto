using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SKUD.Auto.Data;
using SKUD.Auto.Data.Models;
using SKUD.Auto.Services;
using System.Security.Claims;

namespace SKUD.Auto.Controllers
{
    [Controller]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly ApplicationDbContext _db;
        private readonly IPasswordHashingService _passwordHasher;
        private readonly ILogger<AuthController> _logger;

        // Настройки Cookie-аутентификации
        private const string CookieScheme = "SKUD.Auto.Cookies";
        private static readonly TimeSpan LoginExpiry = TimeSpan.FromHours(8);
        private const string LoginClaim = "Login";
        private const string PasswordClaim = "PasswordHash";

        public AuthController(
            ApplicationDbContext db,
            IPasswordHashingService passwordHasher,
            ILogger<AuthController> logger)
        {
            _db = db;
            _passwordHasher = passwordHasher;
            _logger = logger;
        }

        /// <summary>
        /// Вход в систему. Создаёт Cookie-сессию.
        /// </summary>
        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] AuthRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Login) || string.IsNullOrWhiteSpace(request.Password))
                return BadRequest(new { error = "Логин и пароль обязательны" });

            var user = await _db.Users.AsNoTracking()
                .FirstOrDefaultAsync(u => u.Login == request.Login);

            if (user == null)
            {
                _logger.LogWarning("Попытка входа несуществующего пользователя: {Login}", request.Login);
                return Unauthorized(new { error = "Неверный логин или пароль" });
            }

            if (!_passwordHasher.VerifyPassword(user.PasswordHash, request.Password))
            {
                _logger.LogWarning("Неудачная попытка входа для пользователя: {Login}", request.Login);
                return Unauthorized(new { error = "Неверный логин или пароль" });
            }

            var claims = new List<Claim>
            {
                new(ClaimTypes.Name, user.Login),
                new(ClaimTypes.GivenName, user.FullName),
                new(ClaimTypes.Role, user.Role),
                new(LoginClaim, user.Login),
                new(PasswordClaim, user.PasswordHash ?? string.Empty),
            };

            var identity = new ClaimsIdentity(claims, CookieScheme);
            var principal = new ClaimsPrincipal(identity);

            await HttpContext.SignInAsync(
                CookieScheme,
                principal,
                new AuthenticationProperties
                {
                    IsPersistent = true,
                    ExpiresUtc = DateTimeOffset.UtcNow.Add(LoginExpiry)
                });

            _logger.LogInformation("Пользователь вошёл: {Login} ({Name})", user.Login, user.FullName);
            return Ok(new { name = user.FullName, login = user.Login, role = user.Role });
        }

        /// <summary>
        /// Выход из системы. Удаляет Cookie-сессию.
        /// </summary>
        [HttpPost("logout")]
        [Authorize]
        public async Task<IActionResult> Logout()
        {
            var login = User.FindFirst(LoginClaim)?.Value ?? "unknown";
            await HttpContext.SignOutAsync(CookieScheme);
            _logger.LogInformation("Пользователь вышел: {Login}", login);
            return Ok(new { message = "Выход выполнен" });
        }

        /// <summary>
        /// Информация о текущем пользователе.
        /// </summary>
        [HttpGet("me")]
        [Authorize]
        public IActionResult Me()
        {
            return Ok(new
            {
                name = User.FindFirst(ClaimTypes.GivenName)?.Value ?? User.Identity?.Name,
                login = User.FindFirst(LoginClaim)?.Value ?? User.Identity?.Name,
                role = User.FindFirst(ClaimTypes.Role)?.Value ?? "Operator"
            });
        }

        public record AuthRequest(string Login, string Password);
    }
}
