using System.Buffers.Binary;
using Metro2033.Protocol.Packets;

namespace Metro2033.Protocol.Transport;

/// <summary>
/// Кадр TCP: [length 4 BE][AES-GCM(nonce+tag+XPacket)].
/// Length покрывает зашифрованную часть; границы кадра читаются через ReadExactly.
/// </summary>
public static class PacketTransport
{
    public static async Task SendAsync(Stream stream, XPacket packet, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(packet);

        byte[] plaintext = packet.ToPacket();
        byte[] frame = PacketCrypto.Encrypt(plaintext);

        byte[] lengthPrefix = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(lengthPrefix, frame.Length);
        await stream.WriteAsync(lengthPrefix, cancellationToken);
        await stream.WriteAsync(frame, cancellationToken);
        await stream.FlushAsync(cancellationToken);
    }

    public static async Task<XPacket> ReceiveAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);

        byte[] lengthPrefix = new byte[4];
        await stream.ReadExactlyAsync(lengthPrefix, cancellationToken);
        int frameLength = BinaryPrimitives.ReadInt32BigEndian(lengthPrefix);

        if (frameLength < ProtocolLimits.MinPacketSize + ProtocolLimits.EncryptedFrameOverhead ||
            frameLength > ProtocolLimits.MaxPacketSize + ProtocolLimits.EncryptedFrameOverhead)
            throw new InvalidDataException("Недопустимая длина кадра.");

        byte[] frame = new byte[frameLength];
        await stream.ReadExactlyAsync(frame, cancellationToken);

        byte[] plaintext = PacketCrypto.Decrypt(frame);
        return XPacket.Parse(plaintext) ?? throw new InvalidDataException("Некорректный пакет XProtocol.");
    }
}