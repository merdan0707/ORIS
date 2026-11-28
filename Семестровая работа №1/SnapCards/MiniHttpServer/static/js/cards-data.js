'use strict';

(() => {
    const API_URL = '/api/cards/page';
    const FILTERS_URL = '/api/cards/filters';
    const PAGE_SIZE = 48;

    const grid = document.querySelector('.cards-grid');

    if (!grid) return;

    const form = document.querySelector('.cards-controls');
    const searchInput = form?.querySelector('input[name="q"]');
    const sortSelect = form?.querySelector('select[name="sort"]');
    const descCheckbox = form?.querySelector('input[name="desc"]');

    const countElement = document.querySelector('.results__count');
    const totalElement = document.querySelector('.results__total');

    const loadMoreContainer = document.querySelector('.load-more');
    const loadMoreButton = loadMoreContainer?.querySelector('button');
    const loadMoreCounter = loadMoreContainer?.querySelector('.load-more__counter');

    let loadedCount = 0;
    let totalCount = 0;
    let isLoading = false;
    let requestVersion = 0;

    function createElement(tag, className, text = '') {
        const element = document.createElement(tag);

        if (className) {
            element.className = className;
        }

        element.textContent = text;

        return element;
    }

    function getSeriesShortName(seriesName) {
        if (seriesName === 'Starter Card') {
            return 'ST';
        }

        const match = seriesName.match(/Series\s+(\d+)/i);

        if (match) {
            return `S${match[1]}`;
        }

        return seriesName.slice(0, 2).toUpperCase();
    }

    function createCardElement(item) {
        const card = item.Card;

        const listItem = createElement('li', 'cards-grid__item');

        const link = createElement('a', 'card');
        link.href = `api/cards/details?slug=${encodeURIComponent(card.Slug)}`;

        const art = createElement('span', 'card__art');

        if (card.ImagePath) {
            const image = createElement('img', 'card__image');

            image.src = card.ImagePath;
            image.alt = card.Name;
            image.width = 512;
            image.height = 512;
            image.loading = 'lazy';

            art.appendChild(image);
        }

        const header = createElement('span', 'card__header');

        header.appendChild(
            createElement('span', 'card__name', card.Name)
        );

        const badge = createElement(
            'span',
            'card__badge',
            getSeriesShortName(item.SeriesName || '')
        );

        badge.title = item.SeriesName || '';

        header.appendChild(badge);

        link.appendChild(art);
        link.appendChild(header);

        if (card.AbilityText) {
            link.appendChild(
                createElement('span', 'card__ability', card.AbilityText)
            );
        }

        listItem.appendChild(link);

        return listItem;
    }

    function getSelectedValues(name) {
        if (!form) return [];

        return Array.from(
            form.querySelectorAll(`input[name="${name}"]:checked`)
        ).map(input => input.value);
    }

    function buildQueryParams(offset) {
        const params = new URLSearchParams();

        params.set('limit', PAGE_SIZE);
        params.set('offset', offset);

        params.set('search', searchInput?.value.trim() || '');
        params.set('sortBy', sortSelect?.value || 'name');
        params.set('descending', descCheckbox?.checked || false);

        const filterNames = [
            'cost',
            'power',
            'ability',
            'source',
            'status',
            'category',
            'artist',
            'inker',
            'colorist'
        ];

        filterNames.forEach(name => {
            const values = getSelectedValues(name);

            if (values.length > 0) {
                params.set(name, values.join(','));
            }
        });

        return params;
    }

    function updateCounter() {
        if (countElement) {
            countElement.textContent = loadedCount;
        }

        if (totalElement) {
            totalElement.textContent = `of ${totalCount} cards`;
        }

        if (loadMoreCounter) {
            loadMoreCounter.textContent =
                `${loadedCount} / ${totalCount}`;
        }

        if (loadMoreContainer) {
            loadMoreContainer.hidden =
                loadedCount >= totalCount;
        }
    }

    function renderCards(cards) {
        const fragment = document.createDocumentFragment();

        cards.forEach(item => {
            fragment.appendChild(createCardElement(item));
        });

        grid.appendChild(fragment);
    }

    async function loadPage(reset = false) {
        if (isLoading) return;

        if (reset) {
            requestVersion++;

            loadedCount = 0;
            totalCount = 0;

            grid.replaceChildren();
            updateCounter();
        }

        const currentVersion = requestVersion;
        const offset = loadedCount;

        isLoading = true;

        if (loadMoreButton) {
            loadMoreButton.disabled = true;
        }

        try {
            const params = buildQueryParams(offset);

            const response = await fetch(
                `${API_URL}?${params.toString()}`
            );

            if (!response.ok) {
                throw new Error(`HTTP error: ${response.status}`);
            }

            const data = await response.json();

            if (currentVersion !== requestVersion) {
                return;
            }

            if (!data.success || !Array.isArray(data.cards)) {
                throw new Error('Некорректный ответ сервера');
            }

            totalCount = data.total;

            renderCards(data.cards);

            loadedCount += data.cards.length;

            if (loadedCount === 0) {
                grid.appendChild(
                    createElement(
                        'li',
                        'cards-grid__item',
                        'No cards found.'
                    )
                );
            }

            updateCounter();
        } catch (error) {
            if (currentVersion === requestVersion) {
                console.error('Ошибка загрузки карточек:', error);

                if (loadedCount === 0) {
                    grid.replaceChildren(
                        createElement(
                            'li',
                            'cards-grid__item',
                            'Не удалось загрузить карточки. Попробуйте обновить страницу.'
                        )
                    );
                }
            }
        } finally {
            if (currentVersion === requestVersion) {
                isLoading = false;

                if (loadMoreButton) {
                    loadMoreButton.disabled = false;
                }
            }
        }
    }

    function renderFilterGroup(containerId, inputName, options) {
        const container = document.getElementById(containerId);

        if (!container) {
            console.warn(`Filter container not found: ${containerId}`);
            return;
        }

        container.replaceChildren();

        (options || []).forEach(option => {
            const label = document.createElement('label');
            label.className = 'chip';

            const input = document.createElement('input');
            input.className = 'chip__input';
            input.type = 'checkbox';
            input.name = inputName;
            input.value = option.Slug;

            const span = document.createElement('span');
            span.className = 'chip__label';
            span.textContent = option.Name;

            label.append(input, span);
            container.appendChild(label);
        });
    }

    function renderFilterOptions(filters) {
        renderFilterGroup(
            'ability-filter-options',
            'ability',
            filters.Abilities
        );

        renderFilterGroup(
            'source-filter-options',
            'source',
            filters.Series
        );

        renderFilterGroup(
            'category-filter-options',
            'category',
            filters.Categories
        );

        renderFilterGroup(
            'artist-filter-options',
            'artist',
            filters.Artists
        );

        renderFilterGroup(
            'inker-filter-options',
            'inker',
            filters.Inkers
        );

        renderFilterGroup(
            'colorist-filter-options',
            'colorist',
            filters.Colorists
        );
    }

    async function loadFilterOptions() {
        const response = await fetch(FILTERS_URL);

        if (!response.ok) {
            throw new Error(`HTTP error: ${response.status}`);
        }

        const data = await response.json();

        if (!data.success || !data.filters) {
            throw new Error('Некорректный ответ фильтров');
        }

        renderFilterOptions(data.filters);
    }

    async function loadCards() {
        try {
            await loadFilterOptions();
            await loadPage(true);
        } catch (error) {
            console.error('Ошибка загрузки каталога:', error);

            grid.replaceChildren(
                createElement(
                    'li',
                    'cards-grid__item',
                    'Не удалось загрузить каталог. Попробуйте обновить страницу.'
                )
            );
        }
    }

    form?.addEventListener('submit', event => {
        event.preventDefault();
        loadPage(true);
    });

    form?.addEventListener('reset', () => {
        setTimeout(() => loadPage(true), 0);
    });

    const headerSearch = document.querySelector('.header-search');

    headerSearch?.addEventListener('submit', event => {
        event.preventDefault();

        const headerInput = headerSearch.querySelector('input[name="q"]');

        if (headerInput && searchInput) {
            searchInput.value = headerInput.value;
            loadPage(true);
        }
    });

    loadMoreButton?.addEventListener('click', () => {
        loadPage(false);
    });

    loadCards();
})();