namespace Dormitory.Core.Models;

/// <summary>
/// Учетная запись пользователя системы.
/// </summary>
public class UserAccount
{
    public int Id { get; set; }

    public string Login { get; set; } = string.Empty;

    /// <summary>
    /// SHA-256 хеш пароля в шестнадцатеричном виде.
    /// </summary>
    public string PasswordHash { get; set; } = string.Empty;

    public UserRole Role { get; set; } = UserRole.User;

    public int RoleCode => (int)Role;

    public string RoleDisplayName => Role == UserRole.Admin ? "Администратор (1)" : "Пользователь (0)";
}
