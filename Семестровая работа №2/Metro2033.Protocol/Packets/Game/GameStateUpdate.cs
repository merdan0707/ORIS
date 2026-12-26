using Metro2033.Protocol.Attributes;

namespace Metro2033.Protocol.Packets.Game;

/// <summary>Снимок состояния (JSON GameState), персональный для каждого зрителя.</summary>
public class GameStateUpdate
{
    [XField(1)]
    public int StateVersion;

    [XField(2)]
    public byte[] Payload = Array.Empty<byte>();
}