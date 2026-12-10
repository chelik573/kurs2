using System.Windows;

namespace Dormitory.Desktop.Views;

/// <summary>
/// Модальное окно создания нового файла базы данных студентов.
/// </summary>
public partial class CreateDatabaseDialog : Window
{
    public string FileName => FileNameTextBox.Text.Trim();
    public bool SeedSampleData => SeedCheckBox.IsChecked == true;

    public CreateDatabaseDialog()
    {
        InitializeComponent();
        FileNameTextBox.Focus();
    }

    private void CreateButton_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(FileName))
        {
            MessageBox.Show("Введите имя файла базы данных.", "Ошибка ввода",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            FileNameTextBox.Focus();
            return;
        }

        DialogResult = true;
        Close();
    }
}
