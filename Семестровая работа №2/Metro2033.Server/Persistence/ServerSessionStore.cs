using System.Security.Cryptography;
using System.Text.Json;

namespace Metro2033.Server.Persistence;

/// <summary>Хранит серверные токены отдельно от публичного игрового состояния.</summary>
public sealed class ServerSessionStore
{
    private readonly string _path;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public ServerSessionStore(string gameSavePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gameSavePath);
        _path = Path.GetFullPath(gameSavePath) + ".sessions";
    }

    public async Task<IReadOnlyList<ServerSessionRecord>> LoadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            string backupPath = _path + ".bak";
            if (!File.Exists(_path))
                return File.Exists(backupPath)
                    ? await ReadAndValidateAsync(backupPath, cancellationToken)
                    : Array.Empty<ServerSessionRecord>();
            try
            {
                return await ReadAndValidateAsync(_path, cancellationToken);
            }
            catch (Exception primaryException) when (primaryException is InvalidDataException or JsonException or IOException)
            {
                if (!File.Exists(backupPath)) throw;
                try
                {
                    ServerSessionRecord[] recovered = await ReadAndValidateAsync(backupPath, cancellationToken);
                    Console.Error.WriteLine($"Основной файл сессий повреждён; загружена резервная копия: {primaryException.Message}");
                    return recovered;
                }
                catch (Exception backupException) when (backupException is InvalidDataException or JsonException or IOException)
                {
                    throw new InvalidDataException("Основной и резервный файлы серверных сессий повреждены или несовместимы.",
                        new AggregateException(primaryException, backupException));
                }
            }
        }
        finally { _gate.Release(); }
    }

    public async Task SaveAsync(IEnumerable<ServerSessionRecord> records, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(records);
        ServerSessionRecord[] snapshot = records.ToArray();
        if (!AreRecordsValid(snapshot))
            throw new InvalidDataException("Нельзя сохранить некорректный набор серверных сессий.");

        await _gate.WaitAsync(cancellationToken);
        try
        {
            string? directory = Path.GetDirectoryName(_path);
            if (string.IsNullOrWhiteSpace(directory)) throw new InvalidOperationException("Не удалось определить каталог сессий.");
            Directory.CreateDirectory(directory);
            string temporaryPath = _path + ".tmp";
            string backupPath = _path + ".bak";
            string backupTemporaryPath = backupPath + ".tmp";
            try
            {
                await using (var stream = new FileStream(temporaryPath, FileMode.Create, FileAccess.Write,
                    FileShare.None, 4096, FileOptions.Asynchronous | FileOptions.WriteThrough))
                {
                    await JsonSerializer.SerializeAsync(stream, snapshot, Options, cancellationToken);
                    await stream.FlushAsync(cancellationToken);
                }
                if (File.Exists(_path))
                {
                    bool primaryIsValid = false;
                    try { _ = await ReadAndValidateAsync(_path, cancellationToken); primaryIsValid = true; }
                    catch (Exception exception) when (exception is InvalidDataException or JsonException or IOException)
                    {
                        Console.Error.WriteLine($"Текущий файл сессий не прошёл проверку; резервная копия оставлена без изменений: {exception.Message}");
                    }
                    if (primaryIsValid)
                    {
                        File.Copy(_path, backupTemporaryPath, overwrite: true);
                        File.Move(backupTemporaryPath, backupPath, overwrite: true);
                    }
                }
                File.Move(temporaryPath, _path, overwrite: true);
            }
            finally
            {
                TryDeleteTemporaryFile(temporaryPath);
                TryDeleteTemporaryFile(backupTemporaryPath);
            }
        }
        finally { _gate.Release(); }
    }

    private static async Task<ServerSessionRecord[]> ReadAndValidateAsync(string path, CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(path);
        List<ServerSessionRecord>? records = await JsonSerializer.DeserializeAsync<List<ServerSessionRecord>>(stream, Options, cancellationToken);
        records ??= new List<ServerSessionRecord>();
        if (!AreRecordsValid(records))
            throw new InvalidDataException("Файл серверных сессий повреждён или содержит некорректные хеши токенов.");
        return records.ToArray();
    }

    private static void TryDeleteTemporaryFile(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch (IOException exception) { Console.Error.WriteLine($"Не удалось удалить временный файл сессий {path}: {exception.Message}"); }
        catch (UnauthorizedAccessException exception) { Console.Error.WriteLine($"Нет прав для удаления временного файла сессий {path}: {exception.Message}"); }
    }

    public static string HashToken(string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        return Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token)));
    }

    private static bool AreRecordsValid(IReadOnlyCollection<ServerSessionRecord> records)
    {
        if (records.Any(record => record.PlayerId <= 0 ||
            string.IsNullOrWhiteSpace(record.Nickname) ||
            !IsValidTokenHash(record.TokenHash)))
            return false;
        return records.Select(record => record.PlayerId).Distinct().Count() == records.Count &&
            records.Select(record => record.TokenHash).Distinct(StringComparer.Ordinal).Count() == records.Count;
    }

    private static bool IsValidTokenHash(string? value)
    {
        if (value is null || value.Length != 64) return false;
        return value.All(character => character is >= '0' and <= '9' or >= 'A' and <= 'F');
    }
}

public sealed class ServerSessionRecord
{
    public int PlayerId { get; set; }
    public string Nickname { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string TokenHash { get; set; } = string.Empty;
    public string FactionId { get; set; } = string.Empty;
    public string HeroId { get; set; } = string.Empty;
    public string HomeStationSourceId { get; set; } = string.Empty;
    public bool IsReady { get; set; }
}