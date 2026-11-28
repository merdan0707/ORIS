'use strict';

/**
 * Страница списка карт:
 *  - переключатель вида (галерея / компактная / список);
 *  - слайдер «Cards in row» (3–9 карточек в ряду);
 *  - закрытие выпадающих панелей (фильтры, настройки) по клику снаружи и по Escape.
 * Выбранные вид и число колонок запоминаются в localStorage.
 */
(() => {
    const STORAGE_KEYS = {
        view: 'cards.view',
        columns: 'cards.columns',
    };
    const DEFAULT_VIEW = 'gallery';
    const DEFAULT_COLUMNS = 6;
    const VALID_VIEWS = ['gallery', 'compact', 'text'];

    const grid = document.querySelector('.cards-grid');
    if (!grid) return;

    const form = document.querySelector('.cards-controls');
    const viewButtons = document.querySelectorAll('.view-switch__button');
    const columnsRange = document.getElementById('cards-per-row');
    const columnsValue = document.getElementById('cards-per-row-value');

    /* ---------- localStorage с защитой от ошибок ---------- */

    function readStorage(key, fallback) {
        try {
            return localStorage.getItem(key) ?? fallback;
        } catch {
            return fallback;
        }
    }

    function writeStorage(key, value) {
        try {
            localStorage.setItem(key, String(value));
        } catch {
            // не критично: настройка просто не сохранится
        }
    }

    /* ---------- Вид карточек ---------- */

    function setView(view) {
        const safeView = VALID_VIEWS.includes(view) ? view : DEFAULT_VIEW;

        grid.dataset.view = safeView;
        viewButtons.forEach((button) => {
            button.setAttribute('aria-pressed', String(button.dataset.view === safeView));
        });
        writeStorage(STORAGE_KEYS.view, safeView);
    }

    /* ---------- Число карточек в ряду ---------- */

    function setColumns(count) {
        const min = Number(columnsRange.min);
        const max = Number(columnsRange.max);
        const safeCount = Math.min(max, Math.max(min, Number(count) || DEFAULT_COLUMNS));

        grid.style.setProperty('--cards-per-row', safeCount);
        columnsRange.value = safeCount;
        columnsValue.textContent = safeCount;
        writeStorage(STORAGE_KEYS.columns, safeCount);
    }

    /* ---------- Выпадающие панели ---------- */

    function closeOpenPopups(exceptInside = null) {
        document
            .querySelectorAll('.filter[open], .gallery-settings[open]')
            .forEach((popup) => {
                if (!popup.contains(exceptInside)) popup.open = false;
            });
    }

    /* ---------- Подключение событий ---------- */

    viewButtons.forEach((button) => {
        button.addEventListener('click', () => setView(button.dataset.view));
    });

    columnsRange.addEventListener('input', () => setColumns(columnsRange.value));

    // Кнопка Reset возвращает поля формы к исходным значениям,
    // поэтому слайдер нужно заново согласовать с сеткой.
    form.addEventListener('reset', () => {
        setTimeout(() => setColumns(grid.style.getPropertyValue('--cards-per-row')), 0);
    });

    document.addEventListener('click', (event) => closeOpenPopups(event.target));

    document.addEventListener('keydown', (event) => {
        if (event.key === 'Escape') closeOpenPopups();
    });

    /* ---------- Начальное состояние ---------- */

    setView(readStorage(STORAGE_KEYS.view, DEFAULT_VIEW));
    setColumns(readStorage(STORAGE_KEYS.columns, DEFAULT_COLUMNS));
})();