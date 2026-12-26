using System.Net.Sockets;
using Metro2033.Game.Data;
using Metro2033.Server;
using Metro2033.Server.SelfTest;

const int defaultPort = 5050;

// Режим автономной проверки движка: боты доигрывают партию до победы
if (args.Length > 0 && string.Equals(args[0], "selftest", StringComparison.OrdinalIgnoreCase))
{
    bool verbose = args.Contains("--verbose", StringComparer.OrdinalIgnoreCase);
    bool quiet = args.Contains("--quiet", StringComparer.OrdinalIgnoreCase);

    if (args.Contains("--scenarios", StringComparer.OrdinalIgnoreCase))
    {
        Console.WriteLine("Сценарная проверка правил «Метро 2033».");
        Console.WriteLine();
        Environment.ExitCode = ScenarioTests.RunAll();
        return;
    }
    
    int seriesIndex = Array.FindIndex(args, a => string.Equals(a, "--series", StringComparison.OrdinalIgnoreCase));
    if (seriesIndex >= 0)
    {
        int count = seriesIndex + 1 < args.Length && int.TryParse(args[seriesIndex + 1], out int parsedCount)
            ? parsedCount
            : 5;
        if (count is < 1 or > 200)
        {
            Console.Error.WriteLine("Количество партий в серии должно быть от 1 до 200.");
            Environment.ExitCode = 1;
            return;
        }
        Console.WriteLine($"Автопроверка движка: серия из {count} партий.");
        Environment.ExitCode = BotGameRunner.RunSeries(count, verbose);
        return;
    }

    int seed = args.Length > 1 && int.TryParse(args[1], out int parsedSeed) ? parsedSeed : 1;
    Console.WriteLine("Автопроверка движка «Метро 2033»: 4 бота, партия до победы.");
    var content = new GameContentLoader().Load();
    if (!BotGameRunner.VerifyCommandVocabulary(content))
    {
        Environment.ExitCode = 1;
        return;
    }
    Console.WriteLine();
    Environment.ExitCode = BotGameRunner.Run(seed, verbose || !quiet);
    return;
}

// Обычный режим: TCP-сервер партии
string? configuredPort = Environment.GetEnvironmentVariable("METRO2033_PORT");
string? portArgument = args.Length > 0 ? args[0] : configuredPort;
int port = string.IsNullOrWhiteSpace(portArgument)
    ? defaultPort
    : int.TryParse(portArgument, out int parsedPort) ? parsedPort : 0;

if (port is < 1 or > 65535)
{
    Console.Error.WriteLine("Порт должен быть целым числом в диапазоне от 1 до 65535.");
    Console.Error.WriteLine("Запуск сервера:   dotnet run --project Metro2033.Server -- 5050");
    Console.Error.WriteLine("Автопроверка:     dotnet run --project Metro2033.Server -- selftest [seed]");
    Console.Error.WriteLine("Серия проверок:   dotnet run --project Metro2033.Server -- selftest --series 10");
    Environment.ExitCode = 1;
    return;
}

string? savePath = Environment.GetEnvironmentVariable("METRO2033_SAVE_PATH");
var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    stopped.TrySetResult();
};

if (args.Contains("--fresh", StringComparer.OrdinalIgnoreCase))
{
    string effective = string.IsNullOrWhiteSpace(savePath)
        ? Path.Combine(AppContext.BaseDirectory, "Saves", "active-game.json")
        : Path.GetFullPath(savePath);
    string[] suffixes = ["", ".bak", ".tmp", ".bak.tmp", ".sessions", ".sessions.bak", ".sessions.tmp", ".sessions.bak.tmp"];
    foreach (string suffix in suffixes)
    {
        try { if (File.Exists(effective + suffix)) File.Delete(effective + suffix); }
        catch (Exception exception) { Console.Error.WriteLine($"Не удалось удалить {effective + suffix}: {exception.Message}"); }
    }
    Console.WriteLine("Сохранения удалены: сервер стартует с чистого лобби (--fresh).");
}

try
{
    await using var server = await GameServer.CreateAsync(port, savePath);
    server.Start();
    Console.WriteLine($"Ожидание 4 игроков на порту {port}. Нажмите Ctrl+C для остановки.");
    Console.WriteLine(string.IsNullOrWhiteSpace(savePath)
        ? $"Путь сохранения: {Path.Combine(AppContext.BaseDirectory, "Saves", "active-game.json")}"
        : $"Путь сохранения: {Path.GetFullPath(savePath)}");
    Console.WriteLine($"Шифрование кадров: AES-256-GCM (ключ — METRO2033_KEY либо встроенная фраза).");
    await stopped.Task;
}
catch (SocketException exception)
{
    Console.Error.WriteLine($"Не удалось открыть TCP-порт {port}. Возможно, он уже занят: {exception.Message}");
    Environment.ExitCode = 1;
}
catch (InvalidDataException exception)
{
    Console.Error.WriteLine($"Сервер не запущен: сохранённое состояние или сессии не прошли проверку. {exception.Message}");
    Console.Error.WriteLine("Удалите каталог Saves, чтобы начать партию заново.");
    Environment.ExitCode = 1;
}
catch (UnauthorizedAccessException exception)
{
    Console.Error.WriteLine($"Не хватает прав для доступа к файлам сохранения: {exception.Message}");
    Environment.ExitCode = 1;
}
catch (IOException exception)
{
    Console.Error.WriteLine($"Ошибка файловой системы: {exception.Message}");
    Environment.ExitCode = 1;
}