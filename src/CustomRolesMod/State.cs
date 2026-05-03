using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Impostor.Api.Innersloth;
using Impostor.Api.Games;

namespace CustomRolesMod
{
    public enum PlayerRole
    {
        Crewmate,
        Impostor,
        Schildwaechter,
        Illusionist
    }

    public class PlayerState
    {
        public PlayerRole Role { get; set; } = PlayerRole.Crewmate;

        // Schildwächter specific
        public bool ShieldActivationQueued { get; set; }
        public bool ShieldActive { get; set; }
        public int ShieldUsesLeft { get; set; } = 3;
        public DateTimeOffset LastMoveTime { get; set; }
        public DateTimeOffset ShieldEndTime { get; set; }
        public string OriginalName { get; set; }
        public uint OriginalHatId { get; set; }

        // Illusionist specific
        public bool IsTransformed { get; set; }
        public DateTimeOffset TransformationEndTime { get; set; }
        public PlayerAppearance OriginalAppearance { get; set; }
    }

    public class PlayerAppearance
    {
        public string Name { get; set; }
        public ColorType Color { get; set; }
        public uint HatId { get; set; }
        public uint SkinId { get; set; }
        public uint PetId { get; set; }
    }

    public class GameState
    {
        // Key is PlayerId (usually byte)
        public ConcurrentDictionary<int, PlayerState> Players { get; } = new ConcurrentDictionary<int, PlayerState>();
    }

    public static class PluginState
    {
        // Key is GameCode (lobby code)
        public static ConcurrentDictionary<string, GameState> Games { get; } = new ConcurrentDictionary<string, GameState>();

        public static GameState GetGame(string gameCode)
        {
            return Games.GetOrAdd(gameCode, _ => new GameState());
        }

        public static void RemoveGame(string gameCode)
        {
            Games.TryRemove(gameCode, out _);
        }
    }
}
