using System;
using Unity.Netcode;

public struct HandCard : INetworkSerializable
{
    public int instanceId;
    public int cardId;      // index in CardDatabase

    public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
    {
        s.SerializeValue(ref instanceId);
        s.SerializeValue(ref cardId);
    }
}

/// Information both players may see.
public struct PublicInfo : INetworkSerializable, IEquatable<PublicInfo>
{
    public int handCount;
    public int deckCount;
    public int discardCount;
    public int points;

    public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
    {
        s.SerializeValue(ref handCount);
        s.SerializeValue(ref deckCount);
        s.SerializeValue(ref discardCount);
        s.SerializeValue(ref points);
    }

    public bool Equals(PublicInfo o) =>
        handCount == o.handCount && deckCount == o.deckCount &&
        discardCount == o.discardCount && points == o.points;
}