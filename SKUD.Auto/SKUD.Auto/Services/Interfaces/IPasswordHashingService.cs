namespace SKUD.Auto.Services;

/// <summary>
/// Сервис хеширования паролей.
/// </summary>
public interface IPasswordHashingService
{
    string HashPassword(string password);
    bool VerifyPassword(string hash, string password);
}
