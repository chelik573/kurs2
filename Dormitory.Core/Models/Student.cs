namespace Dormitory.Core.Models;

/// <summary>
/// Данные о студенте, претендующем на место в общежитии (Вариант 2).
/// </summary>
public class Student
{
    public int Id { get; set; }

    /// <summary>
    /// Ф.И.О. студента.
    /// </summary>
    public string FullName { get; set; } = string.Empty;

    /// <summary>
    /// Номер учебной группы (например, ПО-17).
    /// </summary>
    public string GroupNumber { get; set; } = string.Empty;

    /// <summary>
    /// Средний балл успеваемости (от 0 до 10).
    /// </summary>
    public double AverageScore { get; set; }

    /// <summary>
    /// Признак участия в общественной деятельности.
    /// </summary>
    public bool HasSocialActivity { get; set; }

    /// <summary>
    /// Доход на одного члена семьи (BYN).
    /// </summary>
    public decimal IncomePerFamilyMember { get; set; }

    public string SocialActivityText => HasSocialActivity ? "Да" : "Нет";
}
