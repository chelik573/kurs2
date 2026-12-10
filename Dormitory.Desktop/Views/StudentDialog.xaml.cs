using System.Globalization;
using System.Windows;
using Dormitory.Core.Models;
using Dormitory.Core.Services;

namespace Dormitory.Desktop.Views;

/// <summary>
/// Модальное окно добавления и редактирования записи о студенте.
/// </summary>
public partial class StudentDialog : Window
{
    public Student ResultStudent { get; private set; }

    public StudentDialog(Student? existing = null)
    {
        InitializeComponent();

        if (existing is null)
        {
            ResultStudent = new Student();
            Title = "Добавить студента";
            TitleTextBlock.Text = "Добавление студента";
        }
        else
        {
            ResultStudent = new Student
            {
                Id = existing.Id,
                FullName = existing.FullName,
                GroupNumber = existing.GroupNumber,
                AverageScore = existing.AverageScore,
                HasSocialActivity = existing.HasSocialActivity,
                IncomePerFamilyMember = existing.IncomePerFamilyMember
            };

            Title = "Редактировать студента";
            TitleTextBlock.Text = "Редактирование студента";
            FullNameTextBox.Text = existing.FullName;
            GroupTextBox.Text = existing.GroupNumber;
            AverageScoreTextBox.Text = existing.AverageScore.ToString("0.00", CultureInfo.InvariantCulture);
            IncomeTextBox.Text = existing.IncomePerFamilyMember.ToString("0.00", CultureInfo.InvariantCulture);
            SocialActivityCheckBox.IsChecked = existing.HasSocialActivity;
        }

        FullNameTextBox.Focus();
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        string scoreRaw = AverageScoreTextBox.Text.Trim().Replace(',', '.');
        string incomeRaw = IncomeTextBox.Text.Trim().Replace(',', '.');

        if (!double.TryParse(scoreRaw, NumberStyles.Float, CultureInfo.InvariantCulture, out double score))
        {
            MessageBox.Show("Введите корректный средний балл (число от 0 до 10).", "Ошибка ввода",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            AverageScoreTextBox.Focus();
            return;
        }

        if (!decimal.TryParse(incomeRaw, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal income))
        {
            MessageBox.Show("Введите корректный доход на члена семьи (число).", "Ошибка ввода",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            IncomeTextBox.Focus();
            return;
        }

        ResultStudent.FullName = FullNameTextBox.Text.Trim();
        ResultStudent.GroupNumber = GroupTextBox.Text.Trim();
        ResultStudent.AverageScore = score;
        ResultStudent.IncomePerFamilyMember = income;
        ResultStudent.HasSocialActivity = SocialActivityCheckBox.IsChecked == true;

        try
        {
            StudentRepository.ValidateStudent(ResultStudent);
            DialogResult = true;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка валидации", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
