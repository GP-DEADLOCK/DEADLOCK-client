using System;
using System.Collections.Generic;
using HalliGalli.Core;

namespace HalliGalli.Network
{
    /// <summary>
    /// C++20 server protocol: newline-delimited JSON. Exactly one flat JSON object per line, terminated by '\n'.
    /// Every object carries "type". Field order in these classes = JSON key order (JsonUtility).
    ///
    /// Client -> Server
    ///   {"type":"JOIN","name":"PlayerName"}
    ///   {"type":"FLIP","playerId":0}
    ///   {"type":"BELL","playerId":0,"stateVersion":1}
    /// Server -> Client
    ///   {"type":"STATE", ...GameStateSnapshot fields...}
    ///   {"type":"BELL_RES","playerId":0,"result":"SUCCESS|NULL|PENALTY","pointsDelta":30,"remainingPermissions":1,"scores":[...]}
    ///   {"type":"GAME_OVER","rankings":[{"playerId":0,"playerName":"A","score":120}, ...]}
    ///   optional: {"type":"WELCOME","playerId":2}   {"type":"ERROR","message":"..."}
    /// </summary>
    public static class PacketType
    {
        public const string Join = "JOIN";
        public const string Flip = "FLIP";
        public const string Bell = "BELL";

        public const string State = "STATE";
        public const string BellResult = "BELL_RES";
        public const string GameOver = "GAME_OVER";
        public const string Welcome = "WELCOME";
        public const string Error = "ERROR";
    }

    public static class BellResultCode
    {
        public const string Success = "SUCCESS";
        public const string Null = "NULL";
        public const string Penalty = "PENALTY";
    }

    // ---------------------------------------------------------------- outgoing

    [Serializable] public class JoinPacket { public string type = PacketType.Join; public string name; }
    [Serializable] public class FlipPacket { public string type = PacketType.Flip; public int playerId; }
    [Serializable] public class BellPacket { public string type = PacketType.Bell; public int playerId; public long stateVersion; }

    // ---------------------------------------------------------------- incoming
    // STATE is parsed straight into GameStateSnapshot (the extra "type" key is ignored).

    [Serializable] public class PacketHeader { public string type; }

    [Serializable]
    public class BellResPacket
    {
        public string type;
        public int playerId;
        public string result;                    // SUCCESS | NULL | PENALTY
        public int pointsDelta;
        public int remainingPermissions = -1;    // -1 = not sent
        public int[] scores;                     // indexed by playerId (optional)
        // Optional extras the server may add. Missing keys keep these defaults.
        public int rank;
        public int bonus;
        public long stateVersion;
    }

    [Serializable]
    public class GameOverPacket
    {
        public string type;
        public List<PlayerState> rankings = new List<PlayerState>();
    }

    [Serializable] public class WelcomePacket { public string type; public int playerId; }
    [Serializable] public class ErrorPacket { public string type; public string message; }
}
