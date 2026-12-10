using Dormitory.Core.Constants;
using Dormitory.Core.Models;

namespace Dormitory.Core.Services;

/// <summary>
/// Сервис выполнения индивидуального задания (Вариант 2):
/// Расчет очередности предоставления места в общежитии.
/// </summary>
public class DormitoryQueueService
{
    /// <summary>
    /// Формирует список очередности заселения при заданной минимальной зарплате.
    /// Правило:
    /// 1) В первую очередь — студенты с доходом на одного члена семьи меньше 2 * МЗП;
    /// 2) Затем — остальные студенты;
    /// 3) Сортировка по убыванию среднего балла, при равенстве баллов — приоритет у общественников.
    /// </summary>
    public List<DormitoryQueueEntry> BuildQueue(IEnumerable<Student> students, decimal minimumWage)
    {
        if (minimumWage <= 0)
        {
            throw new ArgumentException("Размер минимальной зарплаты должен быть больше нуля.", nameof(minimumWage));
        }

        decimal lowIncomeThreshold = minimumWage * AppConstants.LowIncomeMultiplier;

        var ordered = students
            .Select(student => new
            {
                Student = student,
                IsPriority = student.IncomePerFamilyMember < lowIncomeThreshold
            })
            .OrderByDescending(item => item.IsPriority)
            .ThenByDescending(item => item.Student.AverageScore)
            .ThenByDescending(item => item.Student.HasSocialActivity)
            .ThenBy(item => item.Student.FullName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var result = new List<DormitoryQueueEntry>(ordered.Count);
        for (int i = 0; i < ordered.Count; i++)
        {
            result.Add(new DormitoryQueueEntry
            {
                QueuePosition = i + 1,
                Student = ordered[i].Student,
                IsPriorityByIncome = ordered[i].IsPriority
            });
        }

        return result;
    }
}
