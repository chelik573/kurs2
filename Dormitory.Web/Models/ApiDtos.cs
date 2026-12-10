namespace Dormitory.Web.Models;

public record LoginRequest(string Login, string Password);

public record StudentRequest(
    string FullName,
    string GroupNumber,
    double AverageScore,
    bool HasSocialActivity,
    decimal IncomePerFamilyMember);

public record UserRequest(string Login, string? Password, int Role);

public record CreateDatabaseRequest(string FileName, bool SeedSampleData);

public record OpenDatabaseRequest(string FileName);
