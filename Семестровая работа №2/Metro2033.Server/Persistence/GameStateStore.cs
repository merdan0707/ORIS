using System.Text.Json;
using Metro2033.Game.Models;
using Metro2033.Game.Serialization;

namespace Metro2033.Server.Persistence;

/// <summary>Атомарное локальное хранилище последнего снимка партии.</summary>
public sealed class GameStateStore
{
    private const int CurrentFormatVersion = 2;
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _filePath;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public GameStateStore(string? filePath = null)
    {
        _filePath = string.IsNullOrWhiteSpace(filePath)
            ? Path.Combine(AppContext.BaseDirectory, "Saves", "active-game.json")
            : Path.GetFullPath(filePath);
    }

    public async Task SaveAsync(GameState state, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(state);
        Validate(state);
        byte[] payload = GameStateSerializer.Serialize(state);
        var envelope = new SaveEnvelope
        {
            FormatVersion = CurrentFormatVersion,
            SavedAtUtc = DateTimeOffset.UtcNow,
            State = Convert.ToBase64String(payload)
        };
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(envelope, JsonOptions);

        await _gate.WaitAsync(cancellationToken);
        try
        {
            string? directory = Path.GetDirectoryName(_filePath);
            if (string.IsNullOrWhiteSpace(directory)) throw new InvalidOperationException("Не удалось определить каталог сохранения.");
            Directory.CreateDirectory(directory);
            string temporaryPath = _filePath + ".tmp";
            string backupPath = _filePath + ".bak";
            string backupTemporaryPath = backupPath + ".tmp";
            try
            {
                await using (var stream = new FileStream(temporaryPath, FileMode.Create, FileAccess.Write, FileShare.None,
                    81920, FileOptions.Asynchronous | FileOptions.WriteThrough))
                {
                    await stream.WriteAsync(bytes, cancellationToken);
                    await stream.FlushAsync(cancellationToken);
                }
                if (File.Exists(_filePath))
                {
                    bool primaryIsValid = false;
                    try { _ = await ReadAndValidateAsync(_filePath, cancellationToken); primaryIsValid = true; }
                    catch (Exception exception) when (exception is InvalidDataException or JsonException or IOException)
                    {
                        Console.Error.WriteLine($"Текущее сохранение не прошло проверку; резервная копия оставлена без изменений: {exception.Message}");
                    }
                    if (primaryIsValid)
                    {
                        File.Copy(_filePath, backupTemporaryPath, overwrite: true);
                        File.Move(backupTemporaryPath, backupPath, overwrite: true);
                    }
                }
                File.Move(temporaryPath, _filePath, overwrite: true);
            }
            finally
            {
                TryDeleteTemporaryFile(temporaryPath);
                TryDeleteTemporaryFile(backupTemporaryPath);
            }
        }
        finally { _gate.Release(); }
    }

    public async Task<GameState?> LoadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            string backupPath = _filePath + ".bak";
            if (!File.Exists(_filePath))
                return File.Exists(backupPath) ? await ReadAndValidateAsync(backupPath, cancellationToken) : null;
            try
            {
                return await ReadAndValidateAsync(_filePath, cancellationToken);
            }
            catch (Exception primaryException) when (primaryException is InvalidDataException or JsonException or IOException)
            {
                if (!File.Exists(backupPath)) throw;
                try
                {
                    GameState recoveredState = await ReadAndValidateAsync(backupPath, cancellationToken);
                    Console.Error.WriteLine($"Основное сохранение повреждено; загружена резервная копия: {primaryException.Message}");
                    return recoveredState;
                }
                catch (Exception backupException) when (backupException is InvalidDataException or JsonException or IOException)
                {
                    throw new InvalidDataException("Основное и резервное сохранения повреждены или несовместимы.",
                        new AggregateException(primaryException, backupException));
                }
            }
        }
        finally { _gate.Release(); }
    }

    /// <summary>Удаление сохраненной завершённой партии при реванше, чтобы сервер не восстановил её после перезапуска.</summary>
    public async Task ClearAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            TryDeleteTemporaryFile(_filePath);
            TryDeleteTemporaryFile(_filePath + ".bak");
            TryDeleteTemporaryFile(_filePath + ".tmp");
            TryDeleteTemporaryFile(_filePath + ".bak.tmp");
        }
        finally { _gate.Release(); }
    }

    private static void TryDeleteTemporaryFile(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch (IOException exception) { Console.Error.WriteLine($"Не удалось удалить временный файл {path}: {exception.Message}"); }
        catch (UnauthorizedAccessException exception) { Console.Error.WriteLine($"Нет прав для удаления временного файла {path}: {exception.Message}"); }
    }

    private static async Task<GameState> ReadAndValidateAsync(string path, CancellationToken cancellationToken)
    {
        byte[] bytes = await File.ReadAllBytesAsync(path, cancellationToken);
        SaveEnvelope envelope = JsonSerializer.Deserialize<SaveEnvelope>(bytes)
            ?? throw new InvalidDataException("Файл сохранения пуст или повреждён.");
        if (envelope.FormatVersion != CurrentFormatVersion)
            throw new InvalidDataException($"Неподдерживаемая версия сохранения: {envelope.FormatVersion}.");
        if (envelope.SavedAtUtc == default || envelope.SavedAtUtc > DateTimeOffset.UtcNow.AddMinutes(5))
            throw new InvalidDataException("В сохранении указана некорректная дата создания.");
        if (string.IsNullOrWhiteSpace(envelope.State))
            throw new InvalidDataException("В сохранении отсутствует игровое состояние.");
        byte[] stateBytes;
        try { stateBytes = Convert.FromBase64String(envelope.State); }
        catch (FormatException exception) { throw new InvalidDataException("Данные игрового состояния имеют неверный формат.", exception); }
        GameState state = GameStateSerializer.Deserialize(stateBytes);
        Validate(state);
        return state;
    }

    private static void Validate(GameState state)
    {
        if (state.GameId <= 0) throw new InvalidDataException("В сохранении указан некорректный идентификатор партии.");
        if (state.RoundNumber < 1 || state.RoundTrackIndex < 0) throw new InvalidDataException("В сохранении обнаружен некорректный номер раунда или позиция трека.");
        if (!Enum.IsDefined(state.CurrentPhase) || !Enum.IsDefined(state.CurrentStage)) throw new InvalidDataException("В сохранении указана неизвестная игровая фаза или стадия.");
        if (state.Players is null || state.Players.Count is < 2 or > 6) throw new InvalidDataException("В сохранении должно быть от 2 до 6 игроков.");
        if (state.Players.Any(player => player is null || string.IsNullOrWhiteSpace(player.Nickname))) throw new InvalidDataException("В сохранении обнаружен игрок без имени.");
        int[] playerIds = state.Players.Select(player => player.PlayerId).ToArray();
        HashSet<int> knownPlayerIds = playerIds.ToHashSet();
        if (playerIds.Any(id => id <= 0)) throw new InvalidDataException("В сохранении обнаружен некорректный идентификатор игрока.");
        if (knownPlayerIds.Count != playerIds.Length) throw new InvalidDataException("В сохранении обнаружены повторяющиеся идентификаторы игроков.");
        if (!knownPlayerIds.Contains(state.FirstPlayerId)) throw new InvalidDataException("Первый игрок отсутствует в сохранённом составе партии.");
        if (state.CurrentPlayerId is int currentPlayerId && !knownPlayerIds.Contains(currentPlayerId)) throw new InvalidDataException("Текущий игрок отсутствует в сохранённом составе партии.");
        if (state.WinnerPlayerId is int winnerId && !knownPlayerIds.Contains(winnerId)) throw new InvalidDataException("Победитель отсутствует в сохранённом составе партии.");
        if (state.DisconnectedPlayerIds is null ||
            state.DisconnectedPlayerIds.Any(id => !knownPlayerIds.Contains(id)) ||
            state.DisconnectedPlayerIds.Distinct().Count() != state.DisconnectedPlayerIds.Count)
            throw new InvalidDataException("Список отключённых игроков повреждён или содержит неизвестные идентификаторы.");
        if (state.Players.Any(player => player.IsConnected == state.DisconnectedPlayerIds.Contains(player.PlayerId)))
            throw new InvalidDataException("Статусы подключений игроков противоречат списку отключённых игроков.");
        if (!state.IsFinished && state.DisconnectedPlayerIds.Count > 0 && !state.IsPaused)
            throw new InvalidDataException("Партия с отключёнными игроками должна быть приостановлена.");
        if (state.IsFinished && state.WinnerPlayerId is null)
            throw new InvalidDataException("Завершённая партия не содержит идентификатор победителя.");
    }

    private sealed class SaveEnvelope
    {
        public int FormatVersion { get; set; }
        public DateTimeOffset SavedAtUtc { get; set; }
        public string State { get; set; } = string.Empty;
    }
}