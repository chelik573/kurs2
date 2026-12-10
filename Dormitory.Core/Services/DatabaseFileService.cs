using Dormitory.Core.Constants;
using Microsoft.Data.Sqlite;

namespace Dormitory.Core.Services;

/// <summary>
/// Информация о файле базы данных студентов.
/// </summary>
public class DatabaseFileInfo
{
    public string FileName { get; set; } = string.Empty;
    public string FullPath { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public DateTime LastModified { get; set; }
    public bool IsActive { get; set; }
}

/// <summary>
/// Сервис управления файлами баз данных SQLite: создание, открытие, список и удаление.
/// </summary>
public class DatabaseFileService
{
    private readonly string _dataDirectory;

    public DatabaseFileService(string? dataDirectory = null)
    {
        _dataDirectory = dataDirectory ?? AppPaths.GetDataDirectory();
        Directory.CreateDirectory(_dataDirectory);
        EnsureDefaultDatabaseExists();
    }

    public string? GetActiveDatabaseName()
    {
        string configPath = Path.Combine(_dataDirectory, AppConstants.ActiveDbConfigFileName);
        if (!File.Exists(configPath))
        {
            return null;
        }

        string name = File.ReadAllText(configPath).Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        string fullPath = GetDatabasePath(name);
        return File.Exists(fullPath) ? Path.GetFileName(fullPath) : null;
    }

    public string GetActiveDatabasePathOrThrow()
    {
        string? activeName = GetActiveDatabaseName();
        if (string.IsNullOrWhiteSpace(activeName))
        {
            throw new InvalidOperationException(
                "Файл базы данных не открыт или не создан. Создайте либо откройте базу данных во вкладке «База данных».");
        }

        string fullPath = GetDatabasePath(activeName);
        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException("Выбранный файл базы данных не найден на диске.", fullPath);
        }

        return fullPath;
    }

    public List<DatabaseFileInfo> GetAvailableDatabases()
    {
        string? activeName = GetActiveDatabaseName();
        var files = Directory.GetFiles(_dataDirectory, $"*{AppConstants.DatabaseExtension}")
            .Select(path => new FileInfo(path))
            .Where(info => !string.Equals(info.Name, AppConstants.AuthDatabaseFileName, StringComparison.OrdinalIgnoreCase))
            .OrderBy(info => info.Name)
            .Select(info => new DatabaseFileInfo
            {
                FileName = info.Name,
                FullPath = info.FullName,
                SizeBytes = info.Length,
                LastModified = info.LastWriteTime,
                IsActive = string.Equals(info.Name, activeName, StringComparison.OrdinalIgnoreCase)
            })
            .ToList();

        return files;
    }

    public string CreateDatabase(string fileName, bool seedSampleData = true)
    {
        string safeFileName = NormalizeDatabaseFileName(fileName);
        string fullPath = GetDatabasePath(safeFileName);

        if (File.Exists(fullPath))
        {
            throw new InvalidOperationException($"Файл базы данных «{safeFileName}» уже существует.");
        }

        var repo = new StudentRepository(fullPath);
        repo.EnsureSchema();
        if (seedSampleData)
        {
            repo.SeedSampleData();
        }

        SetActiveDatabase(safeFileName);
        return safeFileName;
    }

    public void OpenDatabase(string fileName)
    {
        string safeFileName = NormalizeDatabaseFileName(fileName);
        string fullPath = GetDatabasePath(safeFileName);

        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException($"Файл базы данных «{safeFileName}» не найден.", fullPath);
        }

        var repo = new StudentRepository(fullPath);
        repo.EnsureSchema();
        SetActiveDatabase(safeFileName);
    }

    public void DeleteDatabase(string fileName)
    {
        string safeFileName = NormalizeDatabaseFileName(fileName);
        string fullPath = GetDatabasePath(safeFileName);

        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException($"Файл базы данных «{safeFileName}» не найден.", fullPath);
        }

        // Освобождаем пул соединений SQLite, чтобы Windows не блокировал удаление файла
        SqliteConnection.ClearAllPools();
        File.Delete(fullPath);

        string? activeName = GetActiveDatabaseName();
        if (string.Equals(activeName, safeFileName, StringComparison.OrdinalIgnoreCase) || activeName is null)
        {
            ClearActiveDatabase();
        }
    }

    private void EnsureDefaultDatabaseExists()
    {
        string defaultPath = Path.Combine(_dataDirectory, AppConstants.DefaultStudentsDatabaseFileName);
        string configPath = Path.Combine(_dataDirectory, AppConstants.ActiveDbConfigFileName);

        // Первоначальная инициализация только при самом первом запуске (когда нет ни конфига, ни БД)
        if (!File.Exists(configPath) && !File.Exists(defaultPath))
        {
            var repo = new StudentRepository(defaultPath);
            repo.EnsureSchema();
            repo.SeedSampleData();
            SetActiveDatabase(AppConstants.DefaultStudentsDatabaseFileName);
        }
    }

    private void SetActiveDatabase(string fileName)
    {
        string configPath = Path.Combine(_dataDirectory, AppConstants.ActiveDbConfigFileName);
        File.WriteAllText(configPath, fileName);
    }

    private void ClearActiveDatabase()
    {
        string configPath = Path.Combine(_dataDirectory, AppConstants.ActiveDbConfigFileName);
        File.WriteAllText(configPath, string.Empty);
    }

    private string GetDatabasePath(string fileName)
    {
        string justName = Path.GetFileName(fileName);
        return Path.Combine(_dataDirectory, justName);
    }

    private static string NormalizeDatabaseFileName(string rawName)
    {
        string trimmed = (rawName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            throw new ArgumentException("Укажите имя файла базы данных.");
        }

        string fileName = Path.GetFileName(trimmed);
        if (!fileName.EndsWith(AppConstants.DatabaseExtension, StringComparison.OrdinalIgnoreCase))
        {
            fileName += AppConstants.DatabaseExtension;
        }

        if (string.Equals(fileName, AppConstants.AuthDatabaseFileName, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Имя auth.db зарезервировано для базы учетных записей.");
        }

        char[] invalidChars = Path.GetInvalidFileNameChars();
        if (fileName.IndexOfAny(invalidChars) >= 0)
        {
            throw new ArgumentException("Имя файла содержит недопустимые символы.");
        }

        return fileName;
    }
}
