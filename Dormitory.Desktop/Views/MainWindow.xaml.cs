using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Dormitory.Core.Constants;
using Dormitory.Core.Models;
using Dormitory.Core.Services;

namespace Dormitory.Desktop.Views;

/// <summary>
/// Главное окно приложения (модуль администратора или модуль пользователя).
/// </summary>
public partial class MainWindow : Window
{
    private readonly UserAccount _currentUser;
    private readonly AuthDatabaseService _authService;
    private readonly DatabaseFileService _dbFileService;
    private readonly DormitoryQueueService _queueService = new();

    private readonly bool _isInitialized;
    private bool _isLoggingOut;

    public MainWindow(UserAccount currentUser, AuthDatabaseService authService, DatabaseFileService dbFileService)
    {
        InitializeComponent();

        _currentUser = currentUser;
        _authService = authService;
        _dbFileService = dbFileService;

        ConfigureAccessByRole();
        _isInitialized = true;

        LoadAllData();
    }

    private void ConfigureAccessByRole()
    {
        CurrentUserTextBlock.Text = $"{_currentUser.Login} — {_currentUser.RoleDisplayName}";

        bool isAdmin = _currentUser.Role == UserRole.Admin;
        AdminStudentButtonsPanel.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;
        DatabasesTab.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;
        UsersTab.Visibility = isAdmin ? Visibility.Visible : Visibility.Collapsed;
    }

    private void LoadAllData()
    {
        UpdateActiveDbLabel();
        LoadStudents();
        CalculateQueueSafe(showValidationDialog: false);

        if (_currentUser.Role == UserRole.Admin)
        {
            LoadDatabasesList();
            LoadUsersList();
        }
    }

    private void UpdateActiveDbLabel()
    {
        string? activeDb = _dbFileService.GetActiveDatabaseName();
        ActiveDatabaseTextBlock.Text = string.IsNullOrWhiteSpace(activeDb)
            ? "Активная БД: не выбрана (создайте или откройте файл)"
            : $"Активная БД: {activeDb}";
    }

    private void LoadStudents()
    {
        try
        {
            string dbPath = _dbFileService.GetActiveDatabasePathOrThrow();
            var repo = new StudentRepository(dbPath);

            string query = SearchTextBox.Text.Trim();
            string searchField = (SearchFieldComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "all";
            string sortField = (SortFieldComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "id";
            bool ascending = ((SortDirectionComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "asc") == "asc";

            List<Student> found = repo.Search(query, searchField);
            List<Student> sorted = StudentRepository.Sort(found, sortField, ascending);

            StudentsDataGrid.ItemsSource = sorted;

            if (!string.IsNullOrWhiteSpace(query) && sorted.Count == 0)
            {
                SetStatus($"По запросу «{query}» ничего не найдено.");
            }
            else
            {
                SetStatus($"Загружено записей: {sorted.Count}.");
            }
        }
        catch (Exception ex)
        {
            StudentsDataGrid.ItemsSource = Array.Empty<Student>();
            SetStatus(ex.Message);
        }
    }

    private void CalculateQueueSafe(bool showValidationDialog)
    {
        string raw = MinWageTextBox.Text.Trim().Replace(',', '.');
        if (!decimal.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal minWage) || minWage <= 0)
        {
            if (showValidationDialog)
            {
                MessageBox.Show("Введите корректный положительный размер минимальной зарплаты.", "Ошибка ввода",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            return;
        }

        try
        {
            string dbPath = _dbFileService.GetActiveDatabasePathOrThrow();
            var repo = new StudentRepository(dbPath);
            List<Student> students = repo.GetAll();
            List<DormitoryQueueEntry> queue = _queueService.BuildQueue(students, minWage);

            decimal threshold = minWage * AppConstants.LowIncomeMultiplier;
            QueueRuleTextBlock.Text = $"Порог льготы (2 × МЗП): {threshold:F2} BYN";

            int priorityCount = queue.Count(q => q.IsPriorityByIncome);
            TotalQueueTextBlock.Text = queue.Count.ToString();
            PriorityQueueTextBlock.Text = priorityCount.ToString();
            RegularQueueTextBlock.Text = (queue.Count - priorityCount).ToString();

            QueueDataGrid.ItemsSource = queue;
            if (showValidationDialog)
            {
                SetStatus($"Очередность рассчитана при МЗП = {minWage:F2} BYN (всего в списке: {queue.Count}).");
            }
        }
        catch (Exception ex)
        {
            QueueDataGrid.ItemsSource = Array.Empty<DormitoryQueueEntry>();
            TotalQueueTextBlock.Text = "0";
            PriorityQueueTextBlock.Text = "0";
            RegularQueueTextBlock.Text = "0";
            if (showValidationDialog)
            {
                MessageBox.Show(ex.Message, "Ошибка расчета", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }

    private void LoadDatabasesList()
    {
        DatabasesDataGrid.ItemsSource = _dbFileService.GetAvailableDatabases();
        UpdateActiveDbLabel();
    }

    private void LoadUsersList()
    {
        UsersDataGrid.ItemsSource = _authService.GetAllUsers();
    }

    // --- Обработчики вкладки "Студенты" ---

    private void SearchButton_Click(object sender, RoutedEventArgs e)
    {
        LoadStudents();
        if (StudentsDataGrid.Items.Count == 0 && !string.IsNullOrWhiteSpace(SearchTextBox.Text))
        {
            MessageBox.Show("По заданному критерию ничего не найдено.", "Результаты поиска",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void ResetSearchButton_Click(object sender, RoutedEventArgs e)
    {
        SearchTextBox.Clear();
        SearchFieldComboBox.SelectedIndex = 0;
        SortFieldComboBox.SelectedIndex = 0;
        SortDirectionComboBox.SelectedIndex = 0;
        LoadStudents();
    }

    private void SortOption_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitialized)
        {
            LoadStudents();
        }
    }

    private void RefreshStudentsButton_Click(object sender, RoutedEventArgs e)
    {
        LoadStudents();
        CalculateQueueSafe(showValidationDialog: false);
    }

    private void AddStudentButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string dbPath = _dbFileService.GetActiveDatabasePathOrThrow();
            var dialog = new StudentDialog { Owner = this };
            if (dialog.ShowDialog() == true)
            {
                var repo = new StudentRepository(dbPath);
                repo.Add(dialog.ResultStudent);
                LoadStudents();
                CalculateQueueSafe(showValidationDialog: false);
                SetStatus($"Студент «{dialog.ResultStudent.FullName}» успешно добавлен.");
                MessageBox.Show("Запись о студенте успешно добавлена.", "Успех",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void EditStudentButton_Click(object sender, RoutedEventArgs e)
    {
        if (StudentsDataGrid.SelectedItem is not Student selected)
        {
            MessageBox.Show("Выберите студента в таблице для редактирования.", "Внимание",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        try
        {
            string dbPath = _dbFileService.GetActiveDatabasePathOrThrow();
            var dialog = new StudentDialog(selected) { Owner = this };
            if (dialog.ShowDialog() == true)
            {
                var repo = new StudentRepository(dbPath);
                repo.Update(dialog.ResultStudent);
                LoadStudents();
                CalculateQueueSafe(showValidationDialog: false);
                SetStatus($"Запись о студенте «{dialog.ResultStudent.FullName}» успешно обновлена.");
                MessageBox.Show("Запись успешно обновлена.", "Успех",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void DeleteStudentButton_Click(object sender, RoutedEventArgs e)
    {
        if (StudentsDataGrid.SelectedItem is not Student selected)
        {
            MessageBox.Show("Выберите студента в таблице для удаления.", "Внимание",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        MessageBoxResult confirm = MessageBox.Show(
            $"Вы действительно хотите удалить запись о студенте «{selected.FullName}»?",
            "Подтверждение удаления",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            string dbPath = _dbFileService.GetActiveDatabasePathOrThrow();
            var repo = new StudentRepository(dbPath);
            repo.Delete(selected.Id);
            LoadStudents();
            CalculateQueueSafe(showValidationDialog: false);
            SetStatus($"Запись о студенте «{selected.FullName}» успешно удалена.");
            MessageBox.Show("Запись успешно удалена.", "Успех",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    // --- Обработчики вкладки "Очередь в общежитие" ---

    private void CalculateQueueButton_Click(object sender, RoutedEventArgs e)
    {
        CalculateQueueSafe(showValidationDialog: true);
    }

    // --- Обработчики вкладки "База данных (файлы)" ---

    private void CreateDbButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new CreateDatabaseDialog { Owner = this };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            string createdName = _dbFileService.CreateDatabase(dialog.FileName, dialog.SeedSampleData);
            LoadDatabasesList();
            LoadStudents();
            CalculateQueueSafe(showValidationDialog: false);
            SetStatus($"Файл базы данных «{createdName}» успешно создан и открыт.");
            MessageBox.Show($"Файл базы данных «{createdName}» успешно создан.", "Успех",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка создания БД", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OpenDbButton_Click(object sender, RoutedEventArgs e)
    {
        if (DatabasesDataGrid.SelectedItem is not DatabaseFileInfo selected)
        {
            MessageBox.Show("Выберите файл базы данных в списке.", "Внимание",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        try
        {
            _dbFileService.OpenDatabase(selected.FileName);
            LoadDatabasesList();
            LoadStudents();
            CalculateQueueSafe(showValidationDialog: false);
            SetStatus($"Открыта база данных «{selected.FileName}».");
            MessageBox.Show($"База данных «{selected.FileName}» успешно открыта.", "Успех",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка открытия БД", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void DeleteDbButton_Click(object sender, RoutedEventArgs e)
    {
        if (DatabasesDataGrid.SelectedItem is not DatabaseFileInfo selected)
        {
            MessageBox.Show("Выберите файл базы данных для удаления.", "Внимание",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        MessageBoxResult confirm = MessageBox.Show(
            $"Вы действительно хотите удалить файл базы данных «{selected.FileName}»?",
            "Подтверждение удаления",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            _dbFileService.DeleteDatabase(selected.FileName);
            LoadDatabasesList();
            LoadStudents();
            CalculateQueueSafe(showValidationDialog: false);
            SetStatus($"Файл базы данных «{selected.FileName}» успешно удален.");
            MessageBox.Show($"Файл «{selected.FileName}» успешно удален.", "Успех",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка удаления БД", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void RefreshDbListButton_Click(object sender, RoutedEventArgs e)
    {
        LoadDatabasesList();
        SetStatus("Список файлов баз данных обновлен.");
    }

    // --- Обработчики вкладки "Учетные записи" ---

    private void AddUserButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new UserDialog { Owner = this };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            _authService.AddUser(dialog.UserLogin, dialog.UserPassword!, dialog.SelectedRole);
            LoadUsersList();
            SetStatus($"Учетная запись «{dialog.UserLogin}» успешно добавлена.");
            MessageBox.Show("Учетная запись успешно создана.", "Успех",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void EditUserButton_Click(object sender, RoutedEventArgs e)
    {
        if (UsersDataGrid.SelectedItem is not UserAccount selected)
        {
            MessageBox.Show("Выберите учетную запись в таблице.", "Внимание",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dialog = new UserDialog(selected) { Owner = this };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            _authService.UpdateUser(selected.Id, dialog.UserLogin, dialog.UserPassword, dialog.SelectedRole);
            LoadUsersList();
            SetStatus($"Учетная запись «{dialog.UserLogin}» успешно обновлена.");
            MessageBox.Show("Учетная запись успешно обновлена.", "Успех",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void DeleteUserButton_Click(object sender, RoutedEventArgs e)
    {
        if (UsersDataGrid.SelectedItem is not UserAccount selected)
        {
            MessageBox.Show("Выберите учетную запись для удаления.", "Внимание",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        MessageBoxResult confirm = MessageBox.Show(
            $"Вы действительно хотите удалить учетную запись «{selected.Login}»?",
            "Подтверждение удаления",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            _authService.DeleteUser(selected.Id, _currentUser.Id);
            LoadUsersList();
            SetStatus($"Учетная запись «{selected.Login}» успешно удалена.");
            MessageBox.Show("Учетная запись успешно удалена.", "Успех",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void RefreshUsersButton_Click(object sender, RoutedEventArgs e)
    {
        LoadUsersList();
        SetStatus("Список учетных записей обновлен.");
    }

    // --- Выход и завершение работы ---

    private void LogoutButton_Click(object sender, RoutedEventArgs e)
    {
        _isLoggingOut = true;
        Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);

        if (_isLoggingOut)
        {
            App.ShowLoginWindow(_authService, _dbFileService);
        }
        else
        {
            Application.Current.Shutdown();
        }
    }

    private void SetStatus(string text)
    {
        StatusTextBlock.Text = text;
    }
}
