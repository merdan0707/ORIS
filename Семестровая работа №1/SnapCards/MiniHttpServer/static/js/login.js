'use strict';

/**
 * Страница входа (login.html).
 *
 *  - при открытии проверяет, не вошёл ли пользователь уже (GET /api/auth/me);
 *  - отправляет форму входа (POST /api/auth/login);
 *  - выполняет выход (POST /api/auth/logout).
 */

const loginForm = document.getElementById('loginForm');
const loginButton = document.getElementById('loginButton');
const userInfo = document.getElementById('userInfo');
const usernameElement = document.getElementById('username');
const userRoleElement = document.getElementById('userRole');
const logoutButton = document.getElementById('logoutButton');
const statusMessage = document.getElementById('statusMessage');

/** Сервер может прислать поле как «Success», так и «success» — берём любое. */
function readField(data, name) {
    const lowerName = name.charAt(0).toLowerCase() + name.slice(1);
    return data?.[name] ?? data?.[lowerName];
}

/** Показывает сообщение. type: 'success', 'error' или пусто (нейтральное). */
function showStatus(message, type = '') {
    statusMessage.textContent = message;
    statusMessage.className = type ? `status status--${type}` : 'status';
}

function showLoggedIn(username, role) {
    usernameElement.textContent = username;
    userRoleElement.textContent = role;
    userInfo.hidden = false;
    loginForm.hidden = true;
}

function showLoginForm() {
    userInfo.hidden = true;
    loginForm.hidden = false;
}

async function checkAuth() {
    try {
        const response = await fetch('/api/auth/me', {
            method: 'GET',
            credentials: 'same-origin'
        });

        if (response.status === 401) {
            showLoginForm();
            return;
        }

        const data = await response.json();

        if (!response.ok || !readField(data, 'Success')) {
            showLoginForm();
            return;
        }

        const user = readField(data, 'User');
        showLoggedIn(readField(user, 'Username'), readField(user, 'Role'));
        showStatus('Вы уже авторизованы', 'success');
    } catch (error) {
        showStatus('Не удалось проверить авторизацию: ' + error.message, 'error');
    }
}

async function login(event) {
    event.preventDefault();

    const email = document.getElementById('email').value;
    const password = document.getElementById('password').value;

    showStatus('Выполняется вход...');
    userInfo.hidden = true;
    loginButton.disabled = true;

    try {
        const response = await fetch('/api/auth/login', {
            method: 'POST',
            credentials: 'same-origin',
            headers: {
                'Content-Type': 'application/x-www-form-urlencoded'
            },
            body: new URLSearchParams({ email, password })
        });

        const data = await response.json();
        const message = readField(data, 'Message');

        if (!response.ok || !readField(data, 'Success')) {
            showStatus(message || 'Не удалось выполнить вход', 'error');
            return;
        }

        showLoggedIn(
            readField(data, 'Username') || 'Не указано',
            readField(data, 'Role') || 'Не указана');
        showStatus(message || 'Вход выполнен', 'success');
    } catch (error) {
        showStatus('Ошибка соединения: ' + error.message, 'error');
    } finally {
        loginButton.disabled = false;
    }
}

async function logout() {
    try {
        const response = await fetch('/api/auth/logout', {
            method: 'POST',
            credentials: 'same-origin'
        });

        const data = await response.json();
        const message = readField(data, 'Message');

        if (!response.ok || !readField(data, 'Success')) {
            showStatus(message || 'Не удалось выполнить выход', 'error');
            return;
        }

        loginForm.reset();
        showLoginForm();
        showStatus(message || 'Выход выполнен', 'success');
    } catch (error) {
        showStatus('Ошибка соединения: ' + error.message, 'error');
    }
}

loginForm.addEventListener('submit', login);
logoutButton.addEventListener('click', logout);

checkAuth();
