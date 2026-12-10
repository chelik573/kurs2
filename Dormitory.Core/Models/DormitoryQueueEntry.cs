namespace Dormitory.Core.Models;

/// <summary>
/// Элемент сформированной очереди на предоставление места в общежитии.
/// </summary>
public class DormitoryQueueEntry 
{
    public int QueuePosition { get; set; }

    public Student Student { get; set; } = new();

    /// <summary>
    /// True, если доход на одного члена семьи меньше двух минимальных зарплат.
    /// </summary>
    public bool IsPriorityByIncome { get; set; }

    public string CategoryTitle => IsPriorityByIncome
        ? "Приоритет (< 2 МЗП)"
        : "Общая очередь";
}
