using Dormitory.Core.Constants;
using Dormitory.Core.Models;
using Dormitory.Core.Services;
using Dormitory.Web.Models;
using Microsoft.AspNetCore.DataProtection;

var builder = WebApplication.CreateBuilder(args);

string keysDir = Path.Combine(AppPaths.GetDataDirectory(), "keys");
Directory.CreateDirectory(keysDir);
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(keysDir));

builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.Cookie.Name = "Dormitory.Session";
    options.IdleTimeout = TimeSpan.FromHours(4);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

builder.Services.AddSingleton<AuthDatabaseService>();
builder.Services.AddSingleton<DatabaseFileService>();
builder.Services.AddSingleton<DormitoryQueueService>();

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        ctx.Context.Response.Headers.CacheControl = "no-cache, no-store, must-revalidate";
    }
});
app.UseSession();

const string SessionUserIdKey = "UserId";
const string SessionLoginKey = "UserLogin";
const string SessionRoleKey = "UserRole";

// Вспомогательные методы проверки авторизации и прав администратора
static bool TryGetCurrentUser(HttpContext ctx, out int userId, out string login, out UserRole role)
{
    int? id = ctx.Session.GetInt32(SessionUserIdKey);
    string? userLogin = ctx.Session.GetString(SessionLoginKey);
    int? roleCode = ctx.Session.GetInt32(SessionRoleKey);

    if (id is null || string.IsNullOrEmpty(userLogin) || roleCode is null)
    {
        userId = 0;
        login = string.Empty;
        role = UserRole.User;
        return false;
    }

    userId = id.Value;
    login = userLogin;
    role = (UserRole)roleCode.Value;
    return true;
}

static IResult UnauthorizedResponse() => Results.Json(new { message = "Требуется авторизация." }, statusCode: 401);
static IResult ForbiddenResponse() => Results.Json(new { message = "Недостаточно прав. Доступно только администратору." }, statusCode: 403);

// --- Авторизация ---

app.MapPost("/api/auth/login", (LoginRequest request, HttpContext ctx, AuthDatabaseService authService) =>
{
    if (string.IsNullOrWhiteSpace(request.Login) || string.IsNullOrWhiteSpace(request.Password))
    {
        return Results.BadRequest(new { message = "Введите логин и пароль." });
    }

    UserAccount? user = authService.Authenticate(request.Login, request.Password);
    if (user is null)
    {
        return Results.Json(new { message = "Неверный логин или пароль." }, statusCode: 401);
    }

    ctx.Session.SetInt32(SessionUserIdKey, user.Id);
    ctx.Session.SetString(SessionLoginKey, user.Login);
    ctx.Session.SetInt32(SessionRoleKey, user.RoleCode);

    return Results.Ok(new
    {
        id = user.Id,
        login = user.Login,
        role = user.RoleCode,
        roleName = user.RoleDisplayName
    });
});

app.MapPost("/api/auth/logout", (HttpContext ctx) =>
{
    ctx.Session.Clear();
    return Results.Ok(new { message = "Выход выполнен." });
});

app.MapGet("/api/auth/me", (HttpContext ctx, DatabaseFileService dbFileService) =>
{
    if (!TryGetCurrentUser(ctx, out int userId, out string login, out UserRole role))
    {
        return UnauthorizedResponse();
    }

    return Results.Ok(new
    {
        id = userId,
        login,
        role = (int)role,
        roleName = role == UserRole.Admin ? "Администратор (1)" : "Пользователь (0)",
        activeDatabase = dbFileService.GetActiveDatabaseName()
    });
});

// --- Работа со студентами (чтение доступно всем, изменение — только администратору) ---

app.MapGet("/api/students", (
    HttpContext ctx,
    DatabaseFileService dbFileService,
    string? search,
    string? searchField,
    string? sortBy,
    bool? asc) =>
{
    if (!TryGetCurrentUser(ctx, out _, out _, out _))
    {
        return UnauthorizedResponse();
    }

    try
    {
        string dbPath = dbFileService.GetActiveDatabasePathOrThrow();
        var repo = new StudentRepository(dbPath);
        List<Student> found = repo.Search(search, searchField ?? "all");
        List<Student> sorted = StudentRepository.Sort(found, sortBy ?? "id", asc ?? true);

        return Results.Ok(new
        {
            activeDatabase = dbFileService.GetActiveDatabaseName(),
            items = sorted
        });
    }
    catch (Exception ex)
    {
        return Results.BadRequest(new { message = ex.Message });
    }
});

app.MapPost("/api/students", (StudentRequest request, HttpContext ctx, DatabaseFileService dbFileService) =>
{
    if (!TryGetCurrentUser(ctx, out _, out _, out UserRole role))
    {
        return UnauthorizedResponse();
    }

    if (role != UserRole.Admin)
    {
        return ForbiddenResponse();
    }

    try
    {
        string dbPath = dbFileService.GetActiveDatabasePathOrThrow();
        var repo = new StudentRepository(dbPath);

        var student = new Student
        {
            FullName = request.FullName,
            GroupNumber = request.GroupNumber,
            AverageScore = request.AverageScore,
            HasSocialActivity = request.HasSocialActivity,
            IncomePerFamilyMember = request.IncomePerFamilyMember
        };

        Student created = repo.Add(student);
        return Results.Ok(new { message = "Запись о студенте успешно добавлена.", item = created });
    }
    catch (Exception ex)
    {
        return Results.BadRequest(new { message = ex.Message });
    }
});

app.MapPut("/api/students/{id:int}", (int id, StudentRequest request, HttpContext ctx, DatabaseFileService dbFileService) =>
{
    if (!TryGetCurrentUser(ctx, out _, out _, out UserRole role))
    {
        return UnauthorizedResponse();
    }

    if (role != UserRole.Admin)
    {
        return ForbiddenResponse();
    }

    try
    {
        string dbPath = dbFileService.GetActiveDatabasePathOrThrow();
        var repo = new StudentRepository(dbPath);

        var student = new Student
        {
            Id = id,
            FullName = request.FullName,
            GroupNumber = request.GroupNumber,
            AverageScore = request.AverageScore,
            HasSocialActivity = request.HasSocialActivity,
            IncomePerFamilyMember = request.IncomePerFamilyMember
        };

        repo.Update(student);
        return Results.Ok(new { message = "Запись о студенте успешно обновлена." });
    }
    catch (Exception ex)
    {
        return Results.BadRequest(new { message = ex.Message });
    }
});

app.MapDelete("/api/students/{id:int}", (int id, HttpContext ctx, DatabaseFileService dbFileService) =>
{
    if (!TryGetCurrentUser(ctx, out _, out _, out UserRole role))
    {
        return UnauthorizedResponse();
    }

    if (role != UserRole.Admin)
    {
        return ForbiddenResponse();
    }

    try
    {
        string dbPath = dbFileService.GetActiveDatabasePathOrThrow();
        var repo = new StudentRepository(dbPath);
        repo.Delete(id);
        return Results.Ok(new { message = "Запись о студенте успешно удалена." });
    }
    catch (Exception ex)
    {
        return Results.BadRequest(new { message = ex.Message });
    }
});

// --- Индивидуальное задание (Вариант 2): очередность предоставления места в общежитии ---

app.MapGet("/api/queue", (
    decimal? minWage,
    HttpContext ctx,
    DatabaseFileService dbFileService,
    DormitoryQueueService queueService) =>
{
    if (!TryGetCurrentUser(ctx, out _, out _, out _))
    {
        return UnauthorizedResponse();
    }

    decimal wage = minWage ?? AppConstants.MinWageDefault;
    if (wage <= 0)
    {
        return Results.BadRequest(new { message = "Размер минимальной зарплаты должен быть больше нуля." });
    }

    try
    {
        string dbPath = dbFileService.GetActiveDatabasePathOrThrow();
        var repo = new StudentRepository(dbPath);
        List<Student> students = repo.GetAll();
        List<DormitoryQueueEntry> queue = queueService.BuildQueue(students, wage);
        decimal threshold = wage * AppConstants.LowIncomeMultiplier;
        int priorityCount = queue.Count(q => q.IsPriorityByIncome);

        return Results.Ok(new
        {
            minimumWage = wage,
            threshold,
            totalCount = queue.Count,
            priorityCount,
            regularCount = queue.Count - priorityCount,
            items = queue
        });
    }
    catch (Exception ex)
    {
        return Results.BadRequest(new { message = ex.Message });
    }
});

// --- Управление файлами БД (только администратор) ---

app.MapGet("/api/databases", (HttpContext ctx, DatabaseFileService dbFileService) =>
{
    if (!TryGetCurrentUser(ctx, out _, out _, out UserRole role))
    {
        return UnauthorizedResponse();
    }

    if (role != UserRole.Admin)
    {
        return ForbiddenResponse();
    }

    return Results.Ok(new
    {
        activeDatabase = dbFileService.GetActiveDatabaseName(),
        items = dbFileService.GetAvailableDatabases()
    });
});

app.MapPost("/api/databases", (CreateDatabaseRequest request, HttpContext ctx, DatabaseFileService dbFileService) =>
{
    if (!TryGetCurrentUser(ctx, out _, out _, out UserRole role))
    {
        return UnauthorizedResponse();
    }

    if (role != UserRole.Admin)
    {
        return ForbiddenResponse();
    }

    try
    {
        string createdName = dbFileService.CreateDatabase(request.FileName, request.SeedSampleData);
        return Results.Ok(new { message = $"База данных «{createdName}» успешно создана и открыта.", fileName = createdName });
    }
    catch (Exception ex)
    {
        return Results.BadRequest(new { message = ex.Message });
    }
});

app.MapPost("/api/databases/open", (OpenDatabaseRequest request, HttpContext ctx, DatabaseFileService dbFileService) =>
{
    if (!TryGetCurrentUser(ctx, out _, out _, out UserRole role))
    {
        return UnauthorizedResponse();
    }

    if (role != UserRole.Admin)
    {
        return ForbiddenResponse();
    }

    try
    {
        dbFileService.OpenDatabase(request.FileName);
        return Results.Ok(new { message = $"База данных «{request.FileName}» открыта." });
    }
    catch (Exception ex)
    {
        return Results.BadRequest(new { message = ex.Message });
    }
});

app.MapDelete("/api/databases/{fileName}", (string fileName, HttpContext ctx, DatabaseFileService dbFileService) =>
{
    if (!TryGetCurrentUser(ctx, out _, out _, out UserRole role))
    {
        return UnauthorizedResponse();
    }

    if (role != UserRole.Admin)
    {
        return ForbiddenResponse();
    }

    try
    {
        dbFileService.DeleteDatabase(fileName);
        return Results.Ok(new { message = $"Файл базы данных «{fileName}» успешно удален." });
    }
    catch (Exception ex)
    {
        return Results.BadRequest(new { message = ex.Message });
    }
});

// --- Управление учетными записями (только администратор) ---

app.MapGet("/api/users", (HttpContext ctx, AuthDatabaseService authService) =>
{
    if (!TryGetCurrentUser(ctx, out _, out _, out UserRole role))
    {
        return UnauthorizedResponse();
    }

    if (role != UserRole.Admin)
    {
        return ForbiddenResponse();
    }

    return Results.Ok(new { items = authService.GetAllUsers() });
});

app.MapPost("/api/users", (UserRequest request, HttpContext ctx, AuthDatabaseService authService) =>
{
    if (!TryGetCurrentUser(ctx, out _, out _, out UserRole role))
    {
        return UnauthorizedResponse();
    }

    if (role != UserRole.Admin)
    {
        return ForbiddenResponse();
    }

    try
    {
        var targetRole = Enum.IsDefined(typeof(UserRole), request.Role)
            ? (UserRole)request.Role
            : throw new ArgumentException("Некорректная роль пользователя.");

        UserAccount created = authService.AddUser(request.Login, request.Password ?? string.Empty, targetRole);
        return Results.Ok(new { message = $"Учетная запись «{created.Login}» создана.", item = created });
    }
    catch (Exception ex)
    {
        return Results.BadRequest(new { message = ex.Message });
    }
});

app.MapPut("/api/users/{id:int}", (int id, UserRequest request, HttpContext ctx, AuthDatabaseService authService) =>
{
    if (!TryGetCurrentUser(ctx, out _, out _, out UserRole role))
    {
        return UnauthorizedResponse();
    }

    if (role != UserRole.Admin)
    {
        return ForbiddenResponse();
    }

    try
    {
        var targetRole = Enum.IsDefined(typeof(UserRole), request.Role)
            ? (UserRole)request.Role
            : throw new ArgumentException("Некорректная роль пользователя.");

        authService.UpdateUser(id, request.Login, request.Password, targetRole);
        return Results.Ok(new { message = "Учетная запись успешно обновлена." });
    }
    catch (Exception ex)
    {
        return Results.BadRequest(new { message = ex.Message });
    }
});

app.MapDelete("/api/users/{id:int}", (int id, HttpContext ctx, AuthDatabaseService authService) =>
{
    if (!TryGetCurrentUser(ctx, out int currentUserId, out _, out UserRole role))
    {
        return UnauthorizedResponse();
    }

    if (role != UserRole.Admin)
    {
        return ForbiddenResponse();
    }

    try
    {
        authService.DeleteUser(id, currentUserId);
        return Results.Ok(new { message = "Учетная запись успешно удалена." });
    }
    catch (Exception ex)
    {
        return Results.BadRequest(new { message = ex.Message });
    }
});

app.Run();
