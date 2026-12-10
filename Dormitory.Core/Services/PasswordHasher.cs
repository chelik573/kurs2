using System.Security.Cryptography;
using System.Text;

namespace Dormitory.Core.Services;

/// <summary>
/// Сервис хеширования паролей с использованием алгоритма SHA-256.
/// Пароли никогда не хранятся в открытом виде.
/// </summary>
public static class PasswordHasher
{
    public static string ComputeHash(string password)
    {
        if (string.IsNullOrEmpty(password))
        {
            throw new ArgumentException("Пароль не может быть пустым.", nameof(password));
        }

        byte[] bytes = Encoding.UTF8.GetBytes(password);
        byte[] hashBytes = SHA256.HashData(bytes);
        return Convert.ToHexString(hashBytes).ToLowerInvariant();
    }

    public static bool Verify(string password, string expectedHash)
    {
        if (string.IsNullOrEmpty(password) || string.IsNullOrEmpty(expectedHash))
        {
            return false;
        }

        string actualHash = ComputeHash(password);
        return string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase);
    }
}
