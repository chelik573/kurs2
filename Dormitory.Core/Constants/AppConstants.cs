namespace Dormitory.Core.Constants;

/// <summary>
/// Именованные константы приложения (без магических чисел и строк в логике).
/// </summary>
public static class AppConstants
{
    public const string SolutionFileName = "DormitorySystem.sln";
    public const string DataDirectoryName = "Data";
    public const string AuthDatabaseFileName = "auth.db";
    public const string DefaultStudentsDatabaseFileName = "dormitory_default.db";
    public const string ActiveDbConfigFileName = "active_db.txt";
    public const string DatabaseExtension = ".db";

    public const string DefaultAdminLogin = "admin";
    public const string DefaultAdminPassword = "admin";
    public const string DefaultUserLogin = "user";
    public const string DefaultUserPassword = "user";

    public const double MinAverageScore = 0.0;
    public const double MaxAverageScore = 10.0;
    public const decimal MinIncome = 0m;
    public const decimal MinWageDefault = 726m;
    public const decimal LowIncomeMultiplier = 2m;

    public const int MinLoginLength = 3;
    public const int MinPasswordLength = 4;
}
