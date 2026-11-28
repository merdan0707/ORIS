'use strict';

/**
 * Страница регистрации (register.html).
 * Проверяет поля на стороне клиента и отправляет их на POST /api/auth/register.
 * Сервер проверяет те же правила ещё раз: клиентская проверка его не заменяет.
 */

// Те же правила, что и в базе данных (ограничения CHECK в таблице users)
const USERNAME_PATTERN = /^[A-Za-z0-9_]{3,32}$/;
const EMAIL_PATTERN = /^[^@\s]+@[^@\s]+\.[^@\s]+$/;

const registerForm = document.getElementById('registerForm');
const registerButton = document.getElementById('registerButton');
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

/** Возвращает текст ошибки или пустую строку, если всё верно. */
function validate(username, email, password, confirmPassword) {
    if (!USERNAME_PATTERN.test(username)) {
        return 'Имя пользователя: 3–32 символа, только латинские буквы, цифры и «_»';
    }

    if (!EMAIL_PATTERN.test(email)) {
        return 'Введите корректный email';
    }

    if (password.length < 8) {
        return 'Пароль должен быть не короче 8 символов';
    }

    if (password !== confirmPassword) {
        return 'Пароли не совпадают';
    }

    return '';
}

async function register(event) {
    event.preventDefault();

    const username = document.getElementById('username').value.trim();
    const email = document.getElementById('email').value.trim();
    const password = document.getElementById('password').value;
    const confirmPassword = document.getElementById('confirmPassword').value;

    const validationError = validate(username, email, password, confirmPassword);
    if (validationError) {
        showStatus(validationError, 'error');
        return;
    }

    showStatus('Выполняется регистрация...');
    registerButton.disabled = true;

    try {
        const response = await fetch('/api/auth/register', {
            method: 'POST',
            credentials: 'same-origin',
            headers: {
                'Content-Type': 'application/x-www-form-urlencoded'
            },
            body: new URLSearchParams({ username, email, password })
        });

        const data = await response.json();
        const message = readField(data, 'Message');

        if (!response.ok || !readField(data, 'Success')) {
            showStatus(message || 'Не удалось зарегистрироваться', 'error');
            return;
        }

        showStatus(message || 'Регистрация прошла успешно', 'success');
        registerForm.reset();
    } catch (error) {
        showStatus('Ошибка соединения: ' + error.message, 'error');
    } finally {
        registerButton.disabled = false;
    }
}

registerForm.addEventListener('submit', register);
