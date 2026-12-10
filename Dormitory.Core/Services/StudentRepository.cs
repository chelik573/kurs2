using Dormitory.Core.Constants;
using Dormitory.Core.Models;
using Microsoft.Data.Sqlite;

namespace Dormitory.Core.Services;

/// <summary>
/// Репозиторий для работы со списком студентов в выбранной базе данных SQLite.
/// Поддерживает CRUD, валидацию, поиск и сортировку.
/// </summary>
public class StudentRepository
{
    private readonly string _connectionString;

    public StudentRepository(string databasePath)
    {
        if (string.IsNullOrWhiteSpace(databasePath))
        {
            throw new ArgumentException("Путь к файлу базы данных не указан.", nameof(databasePath));
        }

        _connectionString = $"Data Source={databasePath}";
    }

    public void EnsureSchema()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS Students (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                FullName TEXT NOT NULL,
                GroupNumber TEXT NOT NULL,
                AverageScore REAL NOT NULL,
                HasSocialActivity INTEGER NOT NULL,
                IncomePerFamilyMember REAL NOT NULL
            );
            """;
        cmd.ExecuteNonQuery();
    }

    public List<Student> GetAll()
    {
        EnsureSchema();
        var list = new List<Student>();

        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT Id, FullName, GroupNumber, AverageScore, HasSocialActivity, IncomePerFamilyMember
            FROM Students
            ORDER BY Id;
            """;

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(MapStudent(reader));
        }

        return list;
    }

    public Student Add(Student student)
    {
        ValidateStudent(student);
        EnsureSchema();

        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Students (FullName, GroupNumber, AverageScore, HasSocialActivity, IncomePerFamilyMember)
            VALUES ($fullName, $groupNumber, $score, $social, $income);
            SELECT last_insert_rowid();
            """;
        BindStudentParameters(cmd, student);

        long id = (long)(cmd.ExecuteScalar() ?? 0L);
        student.Id = (int)id;
        return student;
    }

    public void Update(Student student)
    {
        ValidateStudent(student);
        EnsureSchema();

        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            UPDATE Students
            SET FullName = $fullName,
                GroupNumber = $groupNumber,
                AverageScore = $score,
                HasSocialActivity = $social,
                IncomePerFamilyMember = $income
            WHERE Id = $id;
            """;
        BindStudentParameters(cmd, student);
        cmd.Parameters.AddWithValue("$id", student.Id);

        int rows = cmd.ExecuteNonQuery();
        if (rows == 0)
        {
            throw new InvalidOperationException("Запись студента не найдена в базе данных.");
        }
    }

    public void Delete(int id)
    {
        EnsureSchema();

        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        using var cmd = connection.CreateCommand();
        cmd.CommandText = "DELETE FROM Students WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$id", id);

        int rows = cmd.ExecuteNonQuery();
        if (rows == 0)
        {
            throw new InvalidOperationException("Запись студента не найдена для удаления.");
        }
    }

    public List<Student> Search(string? query, string searchField = "all")
    {
        List<Student> all = GetAll();
        if (string.IsNullOrWhiteSpace(query))
        {
            return all;
        }

        string needle = query.Trim();

        return all.Where(s => searchField switch
        {
            "fullName" => s.FullName.Contains(needle, StringComparison.OrdinalIgnoreCase),
            "group" => s.GroupNumber.Contains(needle, StringComparison.OrdinalIgnoreCase),
            "social" => s.SocialActivityText.Contains(needle, StringComparison.OrdinalIgnoreCase),
            _ => s.FullName.Contains(needle, StringComparison.OrdinalIgnoreCase)
                 || s.GroupNumber.Contains(needle, StringComparison.OrdinalIgnoreCase)
                 || s.AverageScore.ToString("0.00").Contains(needle, StringComparison.OrdinalIgnoreCase)
                 || s.IncomePerFamilyMember.ToString("0.00").Contains(needle, StringComparison.OrdinalIgnoreCase)
                 || s.SocialActivityText.Contains(needle, StringComparison.OrdinalIgnoreCase)
        }).ToList();
    }

    public static List<Student> Sort(IEnumerable<Student> students, string sortBy, bool ascending)
    {
        IEnumerable<Student> sorted = sortBy switch
        {
            "group" => ascending
                ? students.OrderBy(s => s.GroupNumber, StringComparer.CurrentCultureIgnoreCase)
                : students.OrderByDescending(s => s.GroupNumber, StringComparer.CurrentCultureIgnoreCase),
            "score" => ascending
                ? students.OrderBy(s => s.AverageScore)
                : students.OrderByDescending(s => s.AverageScore),
            "social" => ascending
                ? students.OrderBy(s => s.HasSocialActivity)
                : students.OrderByDescending(s => s.HasSocialActivity),
            "income" => ascending
                ? students.OrderBy(s => s.IncomePerFamilyMember)
                : students.OrderByDescending(s => s.IncomePerFamilyMember),
            "fullName" => ascending
                ? students.OrderBy(s => s.FullName, StringComparer.CurrentCultureIgnoreCase)
                : students.OrderByDescending(s => s.FullName, StringComparer.CurrentCultureIgnoreCase),
            _ => ascending
                ? students.OrderBy(s => s.Id)
                : students.OrderByDescending(s => s.Id)
        };

        return sorted.ToList();
    }

    public void SeedSampleData()
    {
        EnsureSchema();
        if (GetAll().Count > 0)
        {
            return;
        }

        var samples = new List<Student>
        {
            new() { FullName = "Иванов Алексей Сергеевич", GroupNumber = "ПО-17", AverageScore = 8.60, HasSocialActivity = true, IncomePerFamilyMember = 1150m },
            new() { FullName = "Петрова Мария Дмитриевна", GroupNumber = "ПО-17", AverageScore = 9.20, HasSocialActivity = false, IncomePerFamilyMember = 1850m },
            new() { FullName = "Сидоров Никита Андреевич", GroupNumber = "ПО-17", AverageScore = 7.45, HasSocialActivity = true, IncomePerFamilyMember = 980m },
            new() { FullName = "Козлова Анна Викторовна", GroupNumber = "ПО-18", AverageScore = 8.60, HasSocialActivity = false, IncomePerFamilyMember = 1900m },
            new() { FullName = "Морозов Артем Павлович", GroupNumber = "ПО-18", AverageScore = 8.60, HasSocialActivity = true, IncomePerFamilyMember = 2100m },
            new() { FullName = "Новикова Дарья Игоревна", GroupNumber = "ИИ-21", AverageScore = 9.55, HasSocialActivity = true, IncomePerFamilyMember = 2300m },
            new() { FullName = "Волчек Фёдор Олегович", GroupNumber = "ПО-17", AverageScore = 8.90, HasSocialActivity = true, IncomePerFamilyMember = 1320m },
            new() { FullName = "Савченко Егор Максимович", GroupNumber = "АС-14", AverageScore = 6.80, HasSocialActivity = false, IncomePerFamilyMember = 1100m },
            new() { FullName = "Громова Елизавета Юрьевна", GroupNumber = "ИИ-21", AverageScore = 7.90, HasSocialActivity = false, IncomePerFamilyMember = 1600m },
            new() { FullName = "Кравчук Денис Олегович", GroupNumber = "ПО-18", AverageScore = 9.10, HasSocialActivity = false, IncomePerFamilyMember = 1400m }
        };

        foreach (Student student in samples)
        {
            Add(student);
        }
    }

    public static void ValidateStudent(Student student)
    {
        if (string.IsNullOrWhiteSpace(student.FullName))
        {
            throw new ArgumentException("Укажите Ф.И.О. студента.");
        }

        if (string.IsNullOrWhiteSpace(student.GroupNumber))
        {
            throw new ArgumentException("Укажите номер группы студента.");
        }

        if (student.AverageScore < AppConstants.MinAverageScore || student.AverageScore > AppConstants.MaxAverageScore)
        {
            throw new ArgumentException(
                $"Средний балл должен находиться в диапазоне от {AppConstants.MinAverageScore} до {AppConstants.MaxAverageScore}.");
        }

        if (student.IncomePerFamilyMember < AppConstants.MinIncome)
        {
            throw new ArgumentException("Доход на одного члена семьи не может быть отрицательным.");
        }
    }

    private static void BindStudentParameters(SqliteCommand cmd, Student student)
    {
        cmd.Parameters.AddWithValue("$fullName", student.FullName.Trim());
        cmd.Parameters.AddWithValue("$groupNumber", student.GroupNumber.Trim());
        cmd.Parameters.AddWithValue("$score", Math.Round(student.AverageScore, 2));
        cmd.Parameters.AddWithValue("$social", student.HasSocialActivity ? 1 : 0);
        cmd.Parameters.AddWithValue("$income", Math.Round(student.IncomePerFamilyMember, 2));
    }

    private static Student MapStudent(SqliteDataReader reader)
    {
        return new Student
        {
            Id = reader.GetInt32(0),
            FullName = reader.GetString(1),
            GroupNumber = reader.GetString(2),
            AverageScore = reader.GetDouble(3),
            HasSocialActivity = reader.GetInt32(4) == 1,
            IncomePerFamilyMember = Convert.ToDecimal(reader.GetDouble(5))
        };
    }
}
