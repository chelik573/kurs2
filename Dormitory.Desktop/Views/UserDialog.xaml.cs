using System.Windows;
using System.Windows.Controls;
using Dormitory.Core.Models;

namespace Dormitory.Desktop.Views;

/// <summary>
/// Модальное окно добавления и редактирования учетной записи пользователя.
/// </summary>
public partial class UserDialog : Window
{
    public string UserLogin { get; private set; } = string.Empty;
    public string? UserPassword { get; private set; }
    public UserRole SelectedRole { get; private set; }

    private readonly bool _isEditMode;

    public UserDialog(UserAccount? existing = null)
    {
        InitializeComponent();
        _isEditMode = existing is not null;

        if (existing is not null)
        {
            Title = "Редактировать учетную запись";
            TitleTextBlock.Text = "Редактирование учетной записи";
            PasswordLabel.Text = "Новый пароль (оставьте пустым, чтобы не менять)";
            LoginTextBox.Text = existing.Login;
            RoleComboBox.SelectedIndex = existing.Role == UserRole.Admin ? 1 : 0;
        }

        LoginTextBox.Focus();
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        string login = LoginTextBox.Text.Trim();
        string password = PasswordBox.Password;

        if (string.IsNullOrWhiteSpace(login))
        {
            MessageBox.Show("Введите логин пользователя.", "Ошибка ввода",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            LoginTextBox.Focus();
            return;
        }

        if (!_isEditMode && string.IsNullOrWhiteSpace(password))
        {
            MessageBox.Show("Введите пароль для новой учетной записи.", "Ошибка ввода",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            PasswordBox.Focus();
            return;
        }

        var selectedItem = RoleComboBox.SelectedItem as ComboBoxItem;
        int roleCode = int.Parse(selectedItem?.Tag?.ToString() ?? "0");

        UserLogin = login;
        UserPassword = string.IsNullOrEmpty(password) ? null : password;
        SelectedRole = (UserRole)roleCode;

        DialogResult = true;
        Close();
    }
}
