namespace Metro2033.Protocol;

public static class ProtocolLimits
{
    /// <summary>Максимальный размер одного поля: 1 МБ.</summary>
    public const int MaxFieldSize = 1_048_576;

    /// <summary>Максимальный размер открытого (до шифрования) пакета: 4 МБ.</summary>
    public const int MaxPacketSize = 4_194_304;

    /// <summary>Минимальный размер открытого пакета: заголовок + служебные байты + окончание.</summary>
    public const int MinPacketSize = 8;

    /// <summary>Накладные расходы AES-GCM на кадр: nonce (12) + tag (16).</summary>
    public const int EncryptedFrameOverhead = 28;
}