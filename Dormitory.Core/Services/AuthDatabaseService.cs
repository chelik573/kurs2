using Dormitory.Core.Constants;
using Dormitory.Core.Models;
using Microsoft.Data.Sqlite;

namespace Dormitory.Core.Services;

/// <summary>
/// Сервис авторизации и управления учетными записями пользователей в БД auth.db.
/// </summary>
public class AuthDatabaseService
{
    private readonly string _connectionString;

    public AuthDatabaseService(string? authDbPath = null)
    {
        string path = authDbPath ?? AppPaths.GetAuthDatabasePath();
        _connectionString = $"Data Source={path}";
        EnsureInitialized();
    }

    private void EnsureInitialized()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var createCmd = connection.CreateCommand();
        createCmd.CommandText = """
            CREATE TABLE IF NOT EXISTS Users (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Login TEXT NOT NULL UNIQUE,
                PasswordHash TEXT NOT NULL,
                Role INTEGER NOT NULL CHECK (Role IN (0, 1))
            );
            """;
        createCmd.ExecuteNonQuery();

        // Если таблица пустая, создаем стандартные учетные записи администратора и пользователя
        using var countCmd = connection.CreateCommand();
        countCmd.CommandText = "SELECT COUNT(*) FROM Users;";
        long count = (long)(countCmd.ExecuteScalar() ?? 0L);

        if (count == 0)
        {
            InsertUserInternal(connection, AppConstants.DefaultAdminLogin, AppConstants.DefaultAdminPassword, UserRole.Admin);
            InsertUserInternal(connection, AppConstants.DefaultUserLogin, AppConstants.DefaultUserPassword, UserRole.User);
        }
    }

    public UserAccount? Authenticate(string login, string password)
    {
        if (string.IsNullOrWhiteSpace(login) || string.IsNullOrWhiteSpace(password))
        {
            return null;
        }

        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT Id, Login, PasswordHash, Role FROM Users WHERE Login = $login LIMIT 1;";
        cmd.Parameters.AddWithValue("$login", login.Trim());

        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
        {
            return null;
        }

        var account = MapUser(reader);
        return PasswordHasher.Verify(password, account.PasswordHash) ? account : null;
    }

    public List<UserAccount> GetAllUsers()
    {
        var result = new List<UserAccount>();

        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT Id, Login, PasswordHash, Role FROM Users ORDER BY Id;";

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            result.Add(MapUser(reader));
        }

        return result;
    }

    public UserAccount AddUser(string login, string password, UserRole role)
    {
        string normalizedLogin = ValidateLogin(login);
        ValidatePassword(password);

        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        if (LoginExists(connection, normalizedLogin, excludeId: null))
        {
            throw new InvalidOperationException($"Пользователь с логином «{normalizedLogin}» уже существует.");
        }

        long id = InsertUserInternal(connection, normalizedLogin, password, role);
        return new UserAccount
        {
            Id = (int)id,
            Login = normalizedLogin,
            PasswordHash = PasswordHasher.ComputeHash(password),
            Role = role
        };
    }

    public void UpdateUser(int id, string login, string? newPassword, UserRole role)
    {
        string normalizedLogin = ValidateLogin(login);
        if (!string.IsNullOrEmpty(newPassword))
        {
            ValidatePassword(newPassword);
        }

        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        UserAccount existing = GetByIdInternal(connection, id)
            ?? throw new InvalidOperationException("Учетная запись не найдена.");

        if (LoginExists(connection, normalizedLogin, excludeId: id))
        {
            throw new InvalidOperationException($"Логин «{normalizedLogin}» уже занят другим пользователем.");
        }

        // Не позволяем снять права с единственного администратора
        if (existing.Role == UserRole.Admin && role != UserRole.Admin && CountAdmins(connection) <= 1)
        {
            throw new InvalidOperationException("В системе должен оставаться хотя бы один администратор.");
        }

        string passwordHash = string.IsNullOrWhiteSpace(newPassword)
            ? existing.PasswordHash
            : PasswordHasher.ComputeHash(newPassword);

        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            UPDATE Users
            SET Login = $login, PasswordHash = $hash, Role = $role
            WHERE Id = $id;
            """;
        cmd.Parameters.AddWithValue("$login", normalizedLogin);
        cmd.Parameters.AddWithValue("$hash", passwordHash);
        cmd.Parameters.AddWithValue("$role", (int)role);
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    public void DeleteUser(int id, int currentUserId)
    {
        if (id == currentUserId)
        {
            throw new InvalidOperationException("Нельзя удалить текущую активную учетную запись.");
        }

        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        UserAccount existing = GetByIdInternal(connection, id)
            ?? throw new InvalidOperationException("Учетная запись не найдена.");

        if (existing.Role == UserRole.Admin && CountAdmins(connection) <= 1)
        {
            throw new InvalidOperationException("Нельзя удалить последнего администратора.");
        }

        using var cmd = connection.CreateCommand();
        cmd.CommandText = "DELETE FROM Users WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    private static long InsertUserInternal(SqliteConnection connection, string login, string password, UserRole role)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Users (Login, PasswordHash, Role)
            VALUES ($login, $hash, $role);
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("$login", login);
        cmd.Parameters.AddWithValue("$hash", PasswordHasher.ComputeHash(password));
        cmd.Parameters.AddWithValue("$role", (int)role);

        return (long)(cmd.ExecuteScalar() ?? 0L);
    }

    private static UserAccount? GetByIdInternal(SqliteConnection connection, int id)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT Id, Login, PasswordHash, Role FROM Users WHERE Id = $id LIMIT 1;";
        cmd.Parameters.AddWithValue("$id", id);

        using var reader = cmd.ExecuteReader();
        return reader.Read() ? MapUser(reader) : null;
    }

    private static bool LoginExists(SqliteConnection connection, string login, int? excludeId)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = excludeId.HasValue
            ? "SELECT COUNT(*) FROM Users WHERE Login = $login AND Id <> $id;"
            : "SELECT COUNT(*) FROM Users WHERE Login = $login;";
        cmd.Parameters.AddWithValue("$login", login);
        if (excludeId.HasValue)
        {
            cmd.Parameters.AddWithValue("$id", excludeId.Value);
        }

        long count = (long)(cmd.ExecuteScalar() ?? 0L);
        return count > 0;
    }

    private static long CountAdmins(SqliteConnection connection)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM Users WHERE Role = $role;";
        cmd.Parameters.AddWithValue("$role", (int)UserRole.Admin);
        return (long)(cmd.ExecuteScalar() ?? 0L);
    }

    private static UserAccount MapUser(SqliteDataReader reader)
    {
        return new UserAccount
        {
            Id = reader.GetInt32(0),
            Login = reader.GetString(1),
            PasswordHash = reader.GetString(2),
            Role = (UserRole)reader.GetInt32(3)
        };
    }

    private static string ValidateLogin(string login)
    {
        string trimmed = (login ?? string.Empty).Trim();
        if (trimmed.Length < AppConstants.MinLoginLength)
        {
            throw new ArgumentException($"Логин должен содержать минимум {AppConstants.MinLoginLength} символа.");
        }

        return trimmed;
    }

    private static void ValidatePassword(string password)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < AppConstants.MinPasswordLength)
        {
            throw new ArgumentException($"Пароль должен содержать минимум {AppConstants.MinPasswordLength} символа.");
        }
    }
}
