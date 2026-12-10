using System.Windows;
using Dormitory.Core.Models;
using Dormitory.Core.Services;

namespace Dormitory.Desktop.Views;

/// <summary>
/// Окно авторизации пользователя (первый этап работы программы).
/// </summary>
public partial class LoginWindow : Window
{
    private readonly AuthDatabaseService _authService;
    private readonly DatabaseFileService _dbFileService;

    public UserAccount? AuthenticatedUser { get; private set; }

    public LoginWindow(AuthDatabaseService authService, DatabaseFileService dbFileService)
    {
        InitializeComponent();
        _authService = authService;
        _dbFileService = dbFileService;
        LoginTextBox.Focus();
    }

    private void LoginButton_Click(object sender, RoutedEventArgs e)
    {
        string login = LoginTextBox.Text.Trim();
        string password = PasswordBox.Password;

        if (string.IsNullOrWhiteSpace(login) || string.IsNullOrWhiteSpace(password))
        {
            ShowError("Введите логин и пароль.");
            return;
        }

        try
        {
            UserAccount? account = _authService.Authenticate(login, password);
            if (account is null)
            {
                ShowError("Неверный логин или пароль.");
                PasswordBox.Clear();
                PasswordBox.Focus();
                return;
            }

            AuthenticatedUser = account;
            DialogResult = true;
            Close();
        }
        catch (Exception ex)
        {
            ShowError($"Ошибка авторизации: {ex.Message}");
        }
    }

    private void ShowError(string message)
    {
        ErrorTextBlock.Text = message;
        ErrorTextBlock.Visibility = Visibility.Visible;
    }
}
