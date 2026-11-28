
document.addEventListener('DOMContentLoaded', loadCard);

async function loadCard() {
    const params = new URLSearchParams(window.location.search);
    const slug = params.get('slug');

    if (!slug) {
        showError('В адресе страницы не указан slug карточки.');
        return;
    }

    try {
        const response = await fetch(
            `/api/cards/get?slug=${encodeURIComponent(slug)}`
        );

        const data = await response.json();

        if (!response.ok || !data.success || !data.card) {
            showError(data.message || 'Не удалось загрузить карточку.');
            return;
        }

        renderCard(data.card);
    } catch (error) {
        console.error('Ошибка загрузки карточки:', error);
        showError('Не удалось связаться с сервером.');
    }
}

function renderCard(item) {
    // Основные данные карточки находятся внутри item.Card.
    const card = item.Card;

    if (!card) {
        showError('Сервер вернул некорректные данные карточки.');
        return;
    }

    setText('card-name', card.Name);
    setText('card-cost', card.Cost);
    setText('card-power', card.Power);

    // Изображение
    const image = document.getElementById('card-image');

    if (image && card.ImagePath) {
        image.src = card.ImagePath;
        image.alt = card.Name || 'Card';
    }

    // Способность
    setText(
        'card-ability',
        formatSlugs(item.AbilitySlugs) || 'No Ability'
    );

    // Описание и цитата
    setText('card-description', 
        card.AbilityText || card.FlavorText
    );
    setText('card-flavor',
        card.FlavorText || card.AbilityText
    );

    // Серия
    setText('card-series-code', item.SeriesSlug);
    setText('card-series-name', item.SeriesName);

    // Тип карточки
    setText('card-type', formatSlugs(item.CategorySlugs), 'Character');

    // Статус
    setText(
        'card-status',
        formatName(card.Status)
    );

    // Авторы
    setText('card-artist', item.ArtistName);
    setText('card-inker', item.InkerName);
    setText('card-colorist', item.ColoristName);

    document.title = `${card.Name} — SnapCards`;
}

function setText(id, value, fallback = '—') {
    const element = document.getElementById(id);

    if (element) {
        element.textContent = (value !== null && value !== undefined && value !== '')
            ? value
            : fallback;
    }
}

function formatSlugs(slugs) {
    if (!Array.isArray(slugs) || slugs.length === 0) {
        return '';
    }

    return slugs
        .map(formatName)
        .join(', ');
}

function formatName(value) {
    if (!value) {
        return '—';
    }

    return String(value)
        .replaceAll('-', ' ')
        .replaceAll('_', ' ')
        .replace(/\b\w/g, letter => letter.toUpperCase());
}

function showError(message) {
    console.error(message);

    setText('card-name', 'Ошибка загрузки');
    setText('card-description', message);
}
