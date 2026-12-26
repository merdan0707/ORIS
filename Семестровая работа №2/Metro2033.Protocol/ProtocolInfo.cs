namespace Metro2033.Protocol;

/// <summary>Общие константы протокола. Версия проверяется при подключении.</summary>
public static class ProtocolInfo
{
    public const int Version = 3;

    /// <summary>
    /// Учебная ключевая фраза для AES-256-GCM. Для реальной партии переопределяется
    /// переменной окружения METRO2033_KEY (одинаковой на сервере и всех клиентах).
    /// </summary>
    public const string DefaultEncryptionPassphrase = "metro-2033-hobby-world-2011";
}