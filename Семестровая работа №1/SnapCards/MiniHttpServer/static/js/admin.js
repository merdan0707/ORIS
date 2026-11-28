
document.addEventListener("DOMContentLoaded", () => {
    const statusMessage = document.getElementById("statusMessage");
    const cardsList = document.getElementById("cardsList");
    const searchInput = document.getElementById("searchInput");
    const searchButton = document.getElementById("searchButton");
    const resetButton = document.getElementById("resetButton");

    const cardForm = document.getElementById("cardForm");
    const cardIdInput = document.getElementById("cardId");
    const cancelButton = document.getElementById("cancelButton");

    function setSelectedValues(select, values) {
        const selected = new Set(values.map(String));

        Array.from(select.options).forEach(option => {
            option.selected = selected.has(option.value);
        });
    }

    function setSelectedSlugs(select, slugs) {
        const selected = new Set(slugs);

        Array.from(select.options).forEach(option => {
            option.selected = selected.has(option.dataset.slug);
        });
    }

    function resetCardForm() {
        cardForm.reset();
        cardIdInput.value = "";

        document.getElementById("formTitle").textContent = "Создать карточку";
        document.getElementById("saveButton").textContent =
            "Создать карточку";
    }

    function fillCardForm(item) {
        const card = getValue(item, "Card");

        if (!card) {
            throw new Error("Не удалось получить данные карточки.");
        }

        cardIdInput.value = getValue(card, "Id");

        document.getElementById("slug").value =
            getValue(card, "Slug") ?? "";

        document.getElementById("name").value =
            getValue(card, "Name") ?? "";

        document.getElementById("cost").value =
            getValue(card, "Cost");

        document.getElementById("power").value =
            getValue(card, "Power");

        document.getElementById("abilityText").value =
            getValue(card, "AbilityText") ?? "";

        document.getElementById("flavorText").value =
            getValue(card, "FlavorText") ?? "";

        document.getElementById("imagePath").value =
            getValue(card, "ImagePath") ?? "";

        document.getElementById("status").value =
            getValue(card, "Status");

        document.getElementById("seriesId").value =
            getValue(card, "SeriesId");

        document.getElementById("artistId").value =
            getValue(card, "ArtistId") ?? "";

        document.getElementById("inkerId").value =
            getValue(card, "InkerId") ?? "";

        document.getElementById("coloristId").value =
            getValue(card, "ColoristId") ?? "";

        setSelectedSlugs(
            document.getElementById("abilityIds"),
            getValue(item, "AbilitySlugs") ?? []
        );

        setSelectedSlugs(
            document.getElementById("categoryIds"),
            getValue(item, "CategorySlugs") ?? []
        );

        document.getElementById("formTitle").textContent = "Редактировать карточку";
        document.getElementById("saveButton").textContent =
            "Сохранить изменения";

        cardForm.scrollIntoView({ behavior: "smooth" });
    }
    
    let cards = [];

    // Получение свойства независимо от регистра первой буквы.
    function getValue(object, name) {
        return object?.[name] ?? object?.[name[0].toLowerCase() + name.slice(1)];
    }

    function showMessage(message, isError = false) {
        statusMessage.textContent = message;
        statusMessage.className = isError ? "status status--error" : "status status--success";
    }

    async function apiRequest(url, options = {}) {
        const response = await fetch(url, {
            credentials: "same-origin",
            ...options
        });

        const data = await response.json();

        if (!response.ok || getValue(data, "Success") === false) {
            throw new Error(getValue(data, "Message") || `Ошибка HTTP ${response.status}`);
        }

        return data;
    }

    // Заполнение обычного select.
    function fillSelect(select, items, placeholder = "Не выбрано") {
        // Если передали ID элемента, получаем сам HTML-элемент
        if (typeof select === "string") {
            select = document.getElementById(select);
        }

        if (!select) {
            throw new Error("Не найден select для заполнения.");
        }

        select.innerHTML = "";

        const emptyOption = document.createElement("option");
        emptyOption.value = "";
        emptyOption.textContent = placeholder;

        if (!select.multiple) {
            select.appendChild(emptyOption);
        }

        items.forEach(item => {
            const option = document.createElement("option");

            option.value = getValue(item, "Id");
            option.textContent = getValue(item, "Name");
            option.dataset.slug = getValue(item, "Slug");

            select.appendChild(option);
        });
    }   

    // Заполнение справочников.
    async function loadOptions() {
        const data = await apiRequest("/api/cards/options");
        const options = getValue(data, "Options");

        fillSelect("seriesId", getValue(options, "Series"));
        fillSelect("artistId", getValue(options, "Artists"));
        fillSelect("inkerId", getValue(options, "Artists"));
        fillSelect("coloristId", getValue(options, "Artists"));
        fillSelect("abilityIds", getValue(options, "Abilities"));
        fillSelect("categoryIds", getValue(options, "Categories"));
    }

    // Отображение карточек.
    function renderCards(cardsToRender = cards) {
        cardsList.innerHTML = "";

        if (cardsToRender.length === 0) {
            cardsList.textContent = "Карточки не найдены.";
            return;
        }

        cardsToRender.forEach(item => {
            const card = getValue(item, "Card");

            if (!card) {
                return;
            }

            const container = document.createElement("div");

            const title = document.createElement("h3");
            title.textContent = getValue(card, "Name");

            const info = document.createElement("p");
            info.textContent =
                `ID: ${getValue(card, "Id")} | ` +
                `Slug: ${getValue(card, "Slug")} | ` +
                `Cost: ${getValue(card, "Cost")} | ` +
                `Power: ${getValue(card, "Power")}`;

            // Кнопка редактирования
            const editButton = document.createElement("button");
            editButton.textContent = "Редактировать";

            editButton.addEventListener("click", () => {
                try {
                    fillCardForm(item);
                } catch (error) {
                    showMessage(error.message, true);
                }
            });

            // Кнопка удаления
            const deleteButton = document.createElement("button");
            deleteButton.textContent = "Удалить";

            deleteButton.addEventListener("click", async () => {
                const id = getValue(card, "Id");
                const name = getValue(card, "Name");

                const confirmed = confirm(
                    `Удалить карточку "${name}"?`
                );

                if (!confirmed) {
                    return;
                }

                try {
                    const result = await apiRequest(
                        `/api/cards/delete?id=${id}`,
                        {
                            method: "POST"
                        }
                    );

                    showMessage(
                        getValue(result, "Message") || "Карточка успешно удалена."
                    );

                    await loadCards();

                } catch (error) {
                    showMessage(error.message, true);
                }
            });

            container.appendChild(title);
            container.appendChild(info);
            container.appendChild(editButton);
            container.appendChild(deleteButton);

            cardsList.appendChild(container);
        });
    }


    // Загрузка карточек.
    async function loadCards() {
        const data = await apiRequest("/api/cards/index");

        cards = getValue(data, "Cards") || [];
        renderCards(cards);

        showMessage(`Загружено карточек: ${cards.length}`);
    }

    // Поиск по названию и slug.
    function searchCards() {
        const query = searchInput.value.trim().toLowerCase();

        const filteredCards = cards.filter(item => {
            const card = getValue(item, "Card");

            if (!card) {
                return false;
            }

            const name = String(getValue(card, "Name") ?? "").toLowerCase();
            const slug = String(getValue(card, "Slug") ?? "").toLowerCase();

            return name.includes(query) || slug.includes(query);
        });

        renderCards(filteredCards);

        showMessage(`Найдено карточек: ${filteredCards.length}`);
    }

    searchButton.addEventListener("click", searchCards);

    resetButton.addEventListener("click", () => {
        searchInput.value = "";
        renderCards(cards);
    });

    cardForm.addEventListener("submit", async event => {
        event.preventDefault();

        try {
            const request = {
                Slug: document.getElementById("slug").value.trim(),
                Name: document.getElementById("name").value.trim(),

                Cost: Number(document.getElementById("cost").value),
                Power: Number(document.getElementById("power").value),

                AbilityText:
                    document.getElementById("abilityText").value || null,

                FlavorText:
                    document.getElementById("flavorText").value || null,

                ImagePath:
                    document.getElementById("imagePath").value || null,

                Status: document.getElementById("status").value,

                SeriesId: Number(document.getElementById("seriesId").value),

                ArtistId:
                    Number(document.getElementById("artistId").value) || null,

                InkerId:
                    Number(document.getElementById("inkerId").value) || null,

                ColoristId:
                    Number(document.getElementById("coloristId").value) || null,

                AbilityIds: Array.from(
                    document.getElementById("abilityIds").selectedOptions
                ).map(option => Number(option.value)),

                CategoryIds: Array.from(
                    document.getElementById("categoryIds").selectedOptions
                ).map(option => Number(option.value))
            };

            const id = cardIdInput.value;

            let result;

            if (id) {
                result = await apiRequest(
                    `/api/cards/update?id=${id}`,
                    {
                        method: "POST",
                        headers: {
                            "Content-Type": "application/json"
                        },
                        body: JSON.stringify(request)
                    }
                );
            } else {
                result = await apiRequest(
                    "/api/cards/create",
                    {
                        method: "POST",
                        headers: {
                            "Content-Type": "application/json"
                        },
                        body: JSON.stringify(request)
                    }
                );
            }

            showMessage(getValue(result, "Message") || "Операция выполнена.");

            resetCardForm();

            await loadCards();

        } catch (error) {
            showMessage(error.message, true);
        }
    });

    cancelButton.addEventListener("click", () => {
        resetCardForm();
    });

    async function loadAdmin() {
        try {
            const response = await fetch('/api/auth/me', {
                method: 'GET',
                credentials: 'same-origin'
            });

            if (!response.ok) {
                window.location.href = '/register.html';
                return false;
            }

            const data = await response.json();

            if (!data.Success || !data.User) {
                window.location.href = '/register.html';
                return false;
            }

            const user = data.User;

            if (user.Role !== 'admin') {
                window.location.href = '/register.html';
                return false;
            }

            return true;

        } catch (error) {
            showError('Не удалось загрузить информацию об админ-панели.');
            return false;
        }
    }
    
    // Первоначальная загрузка.
    async function initialize() {
        try {
            const isAdmin = await loadAdmin();

            if (!isAdmin) {
                return;
            }

            await loadOptions();
            await loadCards();

        } catch (error) {
            showMessage(error.message, true);
        }
    }

    initialize();
});
