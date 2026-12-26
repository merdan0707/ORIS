# Metro2033.Game

Игровое ядро не зависит от MAUI, TCP или UI. Все изменяемые игровые данные хранятся в `GameState` и `PlayerGameState`; определения карт и карта метро загружаются `Data/GameContentLoader` из встроенных JSON.

- `Data` — загрузка и валидация исходных каталогов.
- `Models/Content` — DTO исходного JSON.
- `Models/State` — изменяемое состояние партии.
- `Models/Cards`, `Models/Combat`, `Models/Decks`, `Models/Map` — предметные модели.
- `Services/Gameplay` — сборка начального состояния и единая обработка игровых команд.
- Остальные папки `Services` — отдельные подсистемы, используемые игровым процессором.

