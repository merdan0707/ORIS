'use strict';

/**
 * Каркас сайта: боковое меню.
 * Состояние (свёрнуто/развёрнуто) хранится одним классом на <body>,
 * а CSS сам решает, как выглядят меню и контент.
 */
(() => {
    const OPEN_CLASS = 'is-sidebar-open';
    const STORAGE_KEY = 'sidebar.isOpen';

    const toggleButton = document.querySelector('[data-sidebar-toggle]');
    if (!toggleButton) return;

    function readSavedState() {
        try {
            return localStorage.getItem(STORAGE_KEY) === 'true';
        } catch {
            return false; // localStorage может быть недоступен (приватный режим)
        }
    }

    function saveState(isOpen) {
        try {
            localStorage.setItem(STORAGE_KEY, String(isOpen));
        } catch {
            // не критично: меню просто не запомнит состояние
        }
    }

    function setSidebarOpen(isOpen) {
        document.body.classList.toggle(OPEN_CLASS, isOpen);
        toggleButton.setAttribute('aria-expanded', String(isOpen));
        saveState(isOpen);
    }

    toggleButton.addEventListener('click', () => {
        setSidebarOpen(!document.body.classList.contains(OPEN_CLASS));
    });

    setSidebarOpen(readSavedState());
})();
