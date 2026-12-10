using Dormitory.Core.Constants;

namespace Dormitory.Core.Services;

/// <summary>
/// Определяет общую папку Data в корне решения, чтобы GUI и Web-приложение
/// работали с одними и теми же файлами баз данных SQLite.
/// </summary>
public static class AppPaths
{
    public static string GetDataDirectory()
    {
        string? root = FindSolutionRoot(AppContext.BaseDirectory)
                       ?? FindSolutionRoot(Directory.GetCurrentDirectory());

        string baseDir = root ?? AppContext.BaseDirectory;
        string dataDir = Path.Combine(baseDir, AppConstants.DataDirectoryName);
        Directory.CreateDirectory(dataDir);
        return dataDir;
    }

    public static string GetAuthDatabasePath()
    {
        return Path.Combine(GetDataDirectory(), AppConstants.AuthDatabaseFileName);
    }

    public static string GetActiveDbConfigPath()
    {
        return Path.Combine(GetDataDirectory(), AppConstants.ActiveDbConfigFileName);
    }

    public static string GetDefaultStudentsDatabasePath()
    {
        return Path.Combine(GetDataDirectory(), AppConstants.DefaultStudentsDatabaseFileName);
    }

    private static string? FindSolutionRoot(string startPath)
    {
        DirectoryInfo? current = new(startPath);
        while (current is not null)
        {
            string slnPath = Path.Combine(current.FullName, AppConstants.SolutionFileName);
            if (File.Exists(slnPath))
            {
                return current.FullName;
            }
            current = current.Parent;
        }

        return null;
    }
}
