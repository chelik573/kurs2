const state = {
    currentUser: null,
    students: [],
    queue: [],
    confirmAction: null
};

// --- Вспомогательные функции ---

async function apiRequest(url, options = {}) {
    const response = await fetch(url, {
        headers: { "Content-Type": "application/json" },
        ...options
    });

    const data = await response.json().catch(() => ({}));
    if (!response.ok) {
        if (response.status === 401 && state.currentUser !== null) {
            showLoginScreen();
        }
        throw new Error(data.message || "Произошла ошибка при обращении к серверу.");
    }
    return data;
}

function showToast(message, type = "success") {
    const container = document.getElementById("toastContainer");
    const toast = document.createElement("div");
    toast.className = `toast ${type === "error" ? "toast-error" : "toast-success"}`;
    toast.textContent = message;
    container.appendChild(toast);

    setTimeout(() => toast.remove(), 3500);
}

function escapeHtml(value) {
    return String(value ?? "")
        .replaceAll("&", "&amp;")
        .replaceAll("<", "&lt;")
        .replaceAll(">", "&gt;")
        .replaceAll('"', "&quot;");
}

function openModal(id) {
    document.getElementById(id).classList.remove("hidden");
}

function closeModal(id) {
    document.getElementById(id).classList.add("hidden");
}

function askConfirm(message, onConfirm) {
    document.getElementById("confirmMessage").textContent = message;
    state.confirmAction = onConfirm;
    openModal("confirmModal");
}

// --- Авторизация и переключение экранов ---

function showLoginScreen() {
    state.currentUser = null;
    document.getElementById("appSection").classList.add("hidden");
    document.getElementById("loginSection").classList.remove("hidden");
    document.getElementById("loginError").classList.add("hidden");
    document.getElementById("passwordInput").value = "";
}

function showAppScreen(user) {
    state.currentUser = user;
    document.getElementById("loginSection").classList.add("hidden");
    document.getElementById("appSection").classList.remove("hidden");
    document.getElementById("userBadge").textContent = `${user.login} · ${user.roleName}`;

    const isAdmin = user.role === 1;
    document.querySelectorAll(".admin-only").forEach((el) => {
        el.classList.toggle("hidden", !isAdmin);
    });

    activateTab("studentsTab");
    loadStudents();
    calculateQueue(false);
    if (isAdmin) {
        loadDatabases();
        loadUsers();
    }
}

function activateTab(tabId) {
    document.querySelectorAll(".tab-btn").forEach((btn) => {
        btn.classList.toggle("active", btn.dataset.tab === tabId);
    });
    document.querySelectorAll(".tab-panel").forEach((panel) => {
        panel.classList.toggle("active", panel.id === tabId);
    });
}

// --- Студенты ---

async function loadStudents() {
    const search = document.getElementById("searchInput").value.trim();
    const searchField = document.getElementById("searchFieldSelect").value;
    const sortBy = document.getElementById("sortFieldSelect").value;
    const asc = document.getElementById("sortDirSelect").value;

    const params = new URLSearchParams({ search, searchField, sortBy, asc });
    const alertBox = document.getElementById("studentsAlert");
    const tbody = document.getElementById("studentsTableBody");

    try {
        const data = await apiRequest(`/api/students?${params.toString()}`);
        state.students = data.items || [];
        document.getElementById("activeDbBadge").textContent = `БД: ${data.activeDatabase || "не выбрана"}`;

        if (state.students.length === 0) {
            alertBox.textContent = search
                ? `По запросу «${search}» ничего не найдено.`
                : "Список студентов пуст.";
            alertBox.classList.remove("hidden");
            tbody.innerHTML = "";
            return;
        }

        alertBox.classList.add("hidden");
        const isAdmin = state.currentUser?.role === 1;

        tbody.innerHTML = state.students.map((s) => `
            <tr>
                <td>${s.id}</td>
                <td><strong>${escapeHtml(s.fullName)}</strong></td>
                <td><span class="badge badge-blue">${escapeHtml(s.groupNumber)}</span></td>
                <td>${Number(s.averageScore).toFixed(2)}</td>
                <td>
                    <span class="badge ${s.hasSocialActivity ? "badge-green" : "badge-gray"}">
                        ${s.hasSocialActivity ? "Да" : "Нет"}
                    </span>
                </td>
                <td>${Number(s.incomePerFamilyMember).toFixed(2)} BYN</td>
                ${isAdmin ? `
                    <td class="actions-cell">
                        <button class="btn btn-secondary btn-sm" onclick="openEditStudent(${s.id})">Изменить</button>
                        <button class="btn btn-danger btn-sm" onclick="confirmDeleteStudent(${s.id})">Удалить</button>
                    </td>
                ` : ""}
            </tr>
        `).join("");
    } catch (err) {
        tbody.innerHTML = "";
        alertBox.textContent = err.message;
        alertBox.classList.remove("hidden");
        document.getElementById("activeDbBadge").textContent = "БД: не выбрана";
    }
}

function openAddStudent() {
    document.getElementById("studentModalTitle").textContent = "Добавить студента";
    document.getElementById("studentIdInput").value = "";
    document.getElementById("studentFullNameInput").value = "";
    document.getElementById("studentGroupInput").value = "";
    document.getElementById("studentScoreInput").value = "";
    document.getElementById("studentIncomeInput").value = "";
    document.getElementById("studentSocialInput").checked = false;
    openModal("studentModal");
}

window.openEditStudent = function (id) {
    const student = state.students.find((s) => s.id === id);
    if (!student) return;

    document.getElementById("studentModalTitle").textContent = "Редактировать студента";
    document.getElementById("studentIdInput").value = student.id;
    document.getElementById("studentFullNameInput").value = student.fullName;
    document.getElementById("studentGroupInput").value = student.groupNumber;
    document.getElementById("studentScoreInput").value = student.averageScore;
    document.getElementById("studentIncomeInput").value = student.incomePerFamilyMember;
    document.getElementById("studentSocialInput").checked = student.hasSocialActivity;
    openModal("studentModal");
};

window.confirmDeleteStudent = function (id) {
    const student = state.students.find((s) => s.id === id);
    if (!student) return;

    askConfirm(`Вы действительно хотите удалить запись о студенте «${student.fullName}»?`, async () => {
        try {
            const res = await apiRequest(`/api/students/${id}`, { method: "DELETE" });
            showToast(res.message);
            await loadStudents();
            await calculateQueue(false);
        } catch (err) {
            showToast(err.message, "error");
        }
    });
};

// --- Индивидуальное задание: очередь в общежитие ---

async function calculateQueue(notify = true) {
    const minWage = document.getElementById("minWageInput").value;
    const alertBox = document.getElementById("queueAlert");
    const tbody = document.getElementById("queueTableBody");

    try {
        const data = await apiRequest(`/api/queue?minWage=${encodeURIComponent(minWage)}`);
        state.queue = data.items || [];

        document.getElementById("statThreshold").textContent = `${Number(data.threshold).toFixed(2)} BYN`;
        document.getElementById("statTotal").textContent = data.totalCount;
        document.getElementById("statPriority").textContent = data.priorityCount;
        document.getElementById("statRegular").textContent = data.regularCount;

        if (state.queue.length === 0) {
            alertBox.textContent = "В активной базе данных нет записей о студентах.";
            alertBox.classList.remove("hidden");
            tbody.innerHTML = "";
            return;
        }

        alertBox.classList.add("hidden");
        tbody.innerHTML = state.queue.map((entry) => {
            const s = entry.student;
            return `
                <tr class="${entry.isPriorityByIncome ? "priority-row" : ""}">
                    <td><strong>${entry.queuePosition}</strong></td>
                    <td>
                        <span class="badge ${entry.isPriorityByIncome ? "badge-green" : "badge-gray"}">
                            ${escapeHtml(entry.categoryTitle)}
                        </span>
                    </td>
                    <td><strong>${escapeHtml(s.fullName)}</strong></td>
                    <td>${escapeHtml(s.groupNumber)}</td>
                    <td>${Number(s.averageScore).toFixed(2)}</td>
                    <td>${s.hasSocialActivity ? "Да" : "Нет"}</td>
                    <td>${Number(s.incomePerFamilyMember).toFixed(2)}</td>
                </tr>
            `;
        }).join("");

        if (notify) {
            showToast("Очередность предоставления мест успешно рассчитана.");
        }
    } catch (err) {
        tbody.innerHTML = "";
        alertBox.textContent = err.message;
        alertBox.classList.remove("hidden");
        if (notify) {
            showToast(err.message, "error");
        }
    }
}

function exportQueueToCsv() {
    if (state.queue.length === 0) {
        showToast("Нет данных очереди для выгрузки.", "error");
        return;
    }

    const header = ["Место", "Категория", "ФИО", "Группа", "Средний балл", "Общественная деятельность", "Доход (BYN)"];
    const rows = state.queue.map((q) => [
        q.queuePosition,
        q.categoryTitle,
        q.student.fullName,
        q.student.groupNumber,
        Number(q.student.averageScore).toFixed(2),
        q.student.hasSocialActivity ? "Да" : "Нет",
        Number(q.student.incomePerFamilyMember).toFixed(2)
    ]);

    const csvContent = "\uFEFF" + [header, ...rows]
        .map((row) => row.map((v) => `"${String(v).replaceAll('"', '""')}"`).join(";"))
        .join("\n");

    const blob = new Blob([csvContent], { type: "text/csv;charset=utf-8;" });
    const url = URL.createObjectURL(blob);
    const link = document.createElement("a");
    link.href = url;
    link.download = "dormitory_queue.csv";
    link.click();
    URL.revokeObjectURL(url);
}

// --- Файлы баз данных (администратор) ---

async function loadDatabases() {
    if (state.currentUser?.role !== 1) return;

    try {
        const data = await apiRequest("/api/databases");
        const tbody = document.getElementById("databasesTableBody");
        const items = data.items || [];

        if (items.length === 0) {
            tbody.innerHTML = `<tr><td colspan="5">Файлы баз данных отсутствуют. Создайте новую БД.</td></tr>`;
            return;
        }

        tbody.innerHTML = items.map((db) => `
            <tr>
                <td><strong>${escapeHtml(db.fileName)}</strong></td>
                <td>
                    ${db.isActive
                        ? `<span class="badge badge-green">Активна</span>`
                        : `<span class="badge badge-gray">Закрыта</span>`}
                </td>
                <td>${db.sizeBytes} байт</td>
                <td>${new Date(db.lastModified).toLocaleString("ru-RU")}</td>
                <td class="actions-cell">
                    ${db.isActive ? "" : `<button class="btn btn-primary btn-sm" onclick="openDatabase('${escapeHtml(db.fileName)}')">Открыть</button>`}
                    <button class="btn btn-danger btn-sm" onclick="confirmDeleteDatabase('${escapeHtml(db.fileName)}')">Удалить</button>
                </td>
            </tr>
        `).join("");
    } catch (err) {
        showToast(err.message, "error");
    }
}

window.openDatabase = async function (fileName) {
    try {
        const res = await apiRequest("/api/databases/open", {
            method: "POST",
            body: JSON.stringify({ fileName })
        });
        showToast(res.message);
        await loadDatabases();
        await loadStudents();
        await calculateQueue(false);
    } catch (err) {
        showToast(err.message, "error");
    }
};

window.confirmDeleteDatabase = function (fileName) {
    askConfirm(`Вы действительно хотите удалить файл базы данных «${fileName}»?`, async () => {
        try {
            const res = await apiRequest(`/api/databases/${encodeURIComponent(fileName)}`, { method: "DELETE" });
            showToast(res.message);
            await loadDatabases();
            await loadStudents();
            await calculateQueue(false);
        } catch (err) {
            showToast(err.message, "error");
        }
    });
};

// --- Учетные записи (администратор) ---

let cachedUsers = [];

async function loadUsers() {
    if (state.currentUser?.role !== 1) return;

    try {
        const data = await apiRequest("/api/users");
        cachedUsers = data.items || [];
        const tbody = document.getElementById("usersTableBody");

        tbody.innerHTML = cachedUsers.map((u) => `
            <tr>
                <td>${u.id}</td>
                <td><strong>${escapeHtml(u.login)}</strong></td>
                <td>
                    <span class="badge ${u.role === 1 ? "badge-blue" : "badge-gray"}">
                        ${escapeHtml(u.roleDisplayName)}
                    </span>
                </td>
                <td class="hash-cell" title="${escapeHtml(u.passwordHash)}">${escapeHtml(u.passwordHash)}</td>
                <td class="actions-cell">
                    <button class="btn btn-secondary btn-sm" onclick="openEditUser(${u.id})">Изменить</button>
                    <button class="btn btn-danger btn-sm" onclick="confirmDeleteUser(${u.id})">Удалить</button>
                </td>
            </tr>
        `).join("");
    } catch (err) {
        showToast(err.message, "error");
    }
}

function openAddUser() {
    document.getElementById("userModalTitle").textContent = "Добавить учетную запись";
    document.getElementById("userIdInput").value = "";
    document.getElementById("userLoginInput").value = "";
    document.getElementById("userPasswordInput").value = "";
    document.getElementById("userPasswordInput").required = true;
    document.getElementById("userPasswordLabel").textContent = "Пароль";
    document.getElementById("userRoleSelect").value = "0";
    openModal("userModal");
}

window.openEditUser = function (id) {
    const user = cachedUsers.find((u) => u.id === id);
    if (!user) return;

    document.getElementById("userModalTitle").textContent = "Редактировать учетную запись";
    document.getElementById("userIdInput").value = user.id;
    document.getElementById("userLoginInput").value = user.login;
    document.getElementById("userPasswordInput").value = "";
    document.getElementById("userPasswordInput").required = false;
    document.getElementById("userPasswordLabel").textContent = "Новый пароль (оставьте пустым, чтобы не менять)";
    document.getElementById("userRoleSelect").value = String(user.role);
    openModal("userModal");
};

window.confirmDeleteUser = function (id) {
    const user = cachedUsers.find((u) => u.id === id);
    if (!user) return;

    askConfirm(`Вы действительно хотите удалить учетную запись «${user.login}»?`, async () => {
        try {
            const res = await apiRequest(`/api/users/${id}`, { method: "DELETE" });
            showToast(res.message);
            await loadUsers();
        } catch (err) {
            showToast(err.message, "error");
        }
    });
};

// --- Инициализация обработчиков ---

document.addEventListener("DOMContentLoaded", async () => {
    // Проверка активной сессии при обновлении страницы
    try {
        const me = await apiRequest("/api/auth/me");
        showAppScreen(me);
    } catch {
        showLoginScreen();
    }

    document.getElementById("loginForm").addEventListener("submit", async (e) => {
        e.preventDefault();
        const errorBox = document.getElementById("loginError");
        errorBox.classList.add("hidden");

        try {
            const user = await apiRequest("/api/auth/login", {
                method: "POST",
                body: JSON.stringify({
                    login: document.getElementById("loginInput").value.trim(),
                    password: document.getElementById("passwordInput").value
                })
            });
            showAppScreen(user);
            showToast(`Добро пожаловать, ${user.login}!`);
        } catch (err) {
            errorBox.textContent = err.message;
            errorBox.classList.remove("hidden");
        }
    });

    document.getElementById("logoutBtn").addEventListener("click", async () => {
        await apiRequest("/api/auth/logout", { method: "POST" }).catch(() => {});
        showLoginScreen();
    });

    document.querySelectorAll(".tab-btn").forEach((btn) => {
        btn.addEventListener("click", () => activateTab(btn.dataset.tab));
    });

    document.getElementById("searchBtn").addEventListener("click", loadStudents);
    document.getElementById("resetSearchBtn").addEventListener("click", () => {
        document.getElementById("searchInput").value = "";
        document.getElementById("searchFieldSelect").value = "all";
        document.getElementById("sortFieldSelect").value = "id";
        document.getElementById("sortDirSelect").value = "true";
        loadStudents();
    });
    document.getElementById("sortFieldSelect").addEventListener("change", loadStudents);
    document.getElementById("sortDirSelect").addEventListener("change", loadStudents);

    document.getElementById("addStudentBtn").addEventListener("click", openAddStudent);
    document.getElementById("studentForm").addEventListener("submit", async (e) => {
        e.preventDefault();
        const id = document.getElementById("studentIdInput").value;
        const payload = {
            fullName: document.getElementById("studentFullNameInput").value.trim(),
            groupNumber: document.getElementById("studentGroupInput").value.trim(),
            averageScore: Number(document.getElementById("studentScoreInput").value),
            incomePerFamilyMember: Number(document.getElementById("studentIncomeInput").value),
            hasSocialActivity: document.getElementById("studentSocialInput").checked
        };

        try {
            const res = id
                ? await apiRequest(`/api/students/${id}`, { method: "PUT", body: JSON.stringify(payload) })
                : await apiRequest("/api/students", { method: "POST", body: JSON.stringify(payload) });

            closeModal("studentModal");
            showToast(res.message);
            await loadStudents();
            await calculateQueue(false);
        } catch (err) {
            showToast(err.message, "error");
        }
    });

    document.getElementById("queueForm").addEventListener("submit", (e) => {
        e.preventDefault();
        calculateQueue(true);
    });
    document.getElementById("exportCsvBtn").addEventListener("click", exportQueueToCsv);

    document.getElementById("createDbBtn").addEventListener("click", () => {
        document.getElementById("newDbNameInput").value = "";
        document.getElementById("seedDbCheckbox").checked = true;
        openModal("createDbModal");
    });

    document.getElementById("createDbForm").addEventListener("submit", async (e) => {
        e.preventDefault();
        try {
            const res = await apiRequest("/api/databases", {
                method: "POST",
                body: JSON.stringify({
                    fileName: document.getElementById("newDbNameInput").value.trim(),
                    seedSampleData: document.getElementById("seedDbCheckbox").checked
                })
            });
            closeModal("createDbModal");
            showToast(res.message);
            await loadDatabases();
            await loadStudents();
            await calculateQueue(false);
        } catch (err) {
            showToast(err.message, "error");
        }
    });

    document.getElementById("addUserBtn").addEventListener("click", openAddUser);
    document.getElementById("userForm").addEventListener("submit", async (e) => {
        e.preventDefault();
        const id = document.getElementById("userIdInput").value;
        const passwordVal = document.getElementById("userPasswordInput").value;
        const payload = {
            login: document.getElementById("userLoginInput").value.trim(),
            password: passwordVal === "" ? null : passwordVal,
            role: Number(document.getElementById("userRoleSelect").value)
        };

        try {
            const res = id
                ? await apiRequest(`/api/users/${id}`, { method: "PUT", body: JSON.stringify(payload) })
                : await apiRequest("/api/users", { method: "POST", body: JSON.stringify(payload) });

            closeModal("userModal");
            showToast(res.message);
            await loadUsers();
        } catch (err) {
            showToast(err.message, "error");
        }
    });

    document.getElementById("confirmOkBtn").addEventListener("click", async () => {
        const action = state.confirmAction;
        closeModal("confirmModal");
        state.confirmAction = null;
        if (action) await action();
    });

    document.querySelectorAll("[data-close]").forEach((btn) => {
        btn.addEventListener("click", () => closeModal(btn.dataset.close));
    });
});
