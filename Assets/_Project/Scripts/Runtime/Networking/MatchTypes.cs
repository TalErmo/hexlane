using System;
using DefendOrAttack.Core;
using Unity.Collections;
using Unity.Netcode;

namespace DefendOrAttack.Networking
{
    public enum GameMode : byte
    {
        Multiplayer = 0,
        VersusAI = 1,
    }

    /// <summary>Replicated match state machine (GDD Part 3, section 3).</summary>
    public enum MatchPhase : byte
    {
        Lobby = 0,      // Role selection.
        Loading = 1,    // Server is loading the Game scene; waits for every client's "ready".
        Countdown = 2,  // 3, 2, 1, GO — players frozen.
        InGame = 3,
        MatchEnd = 4,
    }

    public enum MatchEndReason : byte
    {
        None = 0,
        BaseDestroyed = 1,
        Forfeit = 2,
    }

    /// <summary>One participant in the match (human or bot). Replicated through a NetworkList.</summary>
    public struct PlayerSlot : INetworkSerializable, IEquatable<PlayerSlot>
    {
        public ulong ClientId;
        public FixedString32Bytes Nickname;
        public Team Team;
        public CharacterRole Role;
        public bool HasRole;
        public bool IsBot;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ClientId);
            serializer.SerializeValue(ref Nickname);
            serializer.SerializeValue(ref Team);
            serializer.SerializeValue(ref Role);
            serializer.SerializeValue(ref HasRole);
            serializer.SerializeValue(ref IsBot);
        }

        public bool Equals(PlayerSlot other) =>
            ClientId == other.ClientId && Nickname.Equals(other.Nickname) && Team == other.Team &&
            Role == other.Role && HasRole == other.HasRole && IsBot == other.IsBot;

        public override bool Equals(object obj) => obj is PlayerSlot other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(ClientId, Team, Role, HasRole, IsBot);
    }
}
