'use strict';

/**
 * Страница профиля (profile.html).
 *
 *  - загружает данные пользователя (GET /api/auth/me);
 *  - показывает ссылку на админ-панель, если роль «admin»;
 *  - выполняет выход (POST /api/auth/logout).
 */

// Куда отправлять пользователя, если он не вошёл или только что вышел
const GUEST_PAGE = '/register.html';

const userNameElement = document.getElementById('userName');
const userEmailElement = document.getElementById('userEmail');
const userRoleElement = document.getElementById('userRole');
const adminLink = document.getElementById('adminLink');
const logoutButton = document.getElementById('logoutButton');
const messageElement = document.getElementById('message');

/** Показывает сообщение об ошибке. */
function showError(message) {
    messageElement.textContent = message;
    messageElement.className = 'status status--error profile-card__message';
}

async function loadProfile() {
    try {
        const response = await fetch('/api/auth/me', {
            method: 'GET',
            credentials: 'same-origin'
        });

        if (!response.ok) {
            window.location.href = GUEST_PAGE;
            return;
        }

        const data = await response.json();

        if (!data.Success || !data.User) {
            window.location.href = GUEST_PAGE;
            return;
        }

        const user = data.User;

        userNameElement.textContent = user.Username;
        userEmailElement.textContent = user.Email;
        userRoleElement.textContent = user.Role;

        // Ссылка только для удобства: доступ к админке проверяет сервер
        if (user.Role === 'admin') {
            adminLink.hidden = false;
        }
    } catch (error) {
        showError('Не удалось загрузить информацию о профиле.');
    }
}

async function logout() {
    try {
        const response = await fetch('/api/auth/logout', {
            method: 'POST',
            credentials: 'same-origin'
        });

        if (response.ok) {
            window.location.href = GUEST_PAGE;
        } else {
            showError('Не удалось выйти из аккаунта.');
        }
    } catch (error) {
        showError('Ошибка при выходе из аккаунта.');
    }
}

logoutButton.addEventListener('click', logout);

loadProfile();
