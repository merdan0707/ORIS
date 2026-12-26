using System.Security.Cryptography;
using System.Text;

namespace Metro2033.Protocol.Transport;

/// <summary>
/// Шифрование кадров протокола: AES-256-GCM.
/// Ключ = SHA-256(ключевая фраза); фраза общая для сервера и клиентов
/// (const по умолчанию либо переменная окружения METRO2033_KEY).
/// Кадр: [nonce 12][tag 16][ciphertext]. Tag проверяет подлинность и целостность.
/// </summary>
internal static class PacketCrypto
{
    // одноразовый номер
    internal const int NonceSize = 12;
    internal const int TagSize = 16;

    private static readonly Lazy<byte[]> Key = new(() =>
    {
        string? environmentPassphrase = Environment.GetEnvironmentVariable("METRO2033_KEY");
        string passphrase = string.IsNullOrWhiteSpace(environmentPassphrase)
            ? ProtocolInfo.DefaultEncryptionPassphrase
            : environmentPassphrase;
        return SHA256.HashData(Encoding.UTF8.GetBytes(passphrase));
    });

    public static byte[] Encrypt(byte[] plaintext)
    {
        byte[] nonce = RandomNumberGenerator.GetBytes(NonceSize);
        byte[] tag = new byte[TagSize];
        byte[] ciphertext = new byte[plaintext.Length];

        using var aes = new AesGcm(Key.Value, TagSize);
        aes.Encrypt(nonce, plaintext, ciphertext, tag);

        byte[] frame = new byte[NonceSize + TagSize + ciphertext.Length];
        Buffer.BlockCopy(nonce, 0, frame, 0, NonceSize);
        Buffer.BlockCopy(tag, 0, frame, NonceSize, TagSize);
        Buffer.BlockCopy(ciphertext, 0, frame, NonceSize + TagSize, ciphertext.Length);
        return frame;
    }

    public static byte[] Decrypt(byte[] frame)
    {
        if (frame.Length < NonceSize + TagSize)
            throw new InvalidDataException("Зашифрованный кадр повреждён.");

        ReadOnlySpan<byte> nonce = frame.AsSpan(0, NonceSize);
        ReadOnlySpan<byte> tag = frame.AsSpan(NonceSize, TagSize);
        ReadOnlySpan<byte> ciphertext = frame.AsSpan(NonceSize + TagSize);
        byte[] plaintext = new byte[ciphertext.Length];

        try
        {
            using var aes = new AesGcm(Key.Value, TagSize);
            aes.Decrypt(nonce, ciphertext, tag, plaintext);
        }
        catch (CryptographicException exception)
        {
            throw new InvalidDataException(
                "Пакет не прошёл проверку подлинности AES-GCM: ключи сервера и клиента не совпадают или данные повреждены.",
                exception);
        }
        return plaintext;
    }
}