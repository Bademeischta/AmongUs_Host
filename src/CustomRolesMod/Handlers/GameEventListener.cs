using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Impostor.Api.Events;
using Impostor.Api.Events.Player;
using Impostor.Api.Events.Game;
using Impostor.Api.Games;
using Impostor.Api.Innersloth;
using Impostor.Api.Net;
using Impostor.Api.Net.Rpc;
using Microsoft.Extensions.Logging;

namespace CustomRolesMod.Handlers
{
    public class GameEventListener : IEventListener
    {
        private readonly ILogger _logger;
        private static readonly ThreadLocal<Random> _random = new ThreadLocal<Random>(() => new Random());

        public GameEventListener(ILogger logger)
        {
            _logger = logger;
        }

        private Random Random => _random.Value;

        [EventListener]
        public void OnGameStarted(IGameStartedEvent e)
        {
            var gameCode = e.Game.Code.Code;
            _logger.LogInformation($"Game {gameCode} started. Assigning roles.");

            var gameState = PluginState.GetGame(gameCode);
            gameState.Players.Clear();

            var players = e.Game.Players.ToList();
            var impostors = players.Where(p => p.Character.PlayerInfo.IsImpostor).ToList();
            var crewmates = players.Where(p => !p.Character.PlayerInfo.IsImpostor).ToList();

            // Assign Schildwächter
            if (crewmates.Count > 0)
            {
                var sw = crewmates[Random.Next(crewmates.Count)];
                gameState.Players[sw.Character.PlayerId] = new PlayerState
                {
                    Role = PlayerRole.Schildwaechter,
                    OriginalName = sw.Character.PlayerInfo.PlayerName,
                    OriginalHatId = sw.Character.PlayerInfo.HatId,
                    LastMoveTime = DateTimeOffset.UtcNow
                };
                _logger.LogInformation($"Assigned Schildwächter to {sw.Character.PlayerInfo.PlayerName} in {gameCode}");
            }

            // Assign Illusionist
            if (impostors.Count > 0)
            {
                var illu = impostors[Random.Next(impostors.Count)];
                gameState.Players[illu.Character.PlayerId] = new PlayerState { Role = PlayerRole.Illusionist };
                _logger.LogInformation($"Assigned Illusionist to {illu.Character.PlayerInfo.PlayerName} in {gameCode}");
            }

            // Initialize others
            foreach (var p in players)
            {
                if (!gameState.Players.ContainsKey(p.Character.PlayerId))
                {
                    gameState.Players[p.Character.PlayerId] = new PlayerState
                    {
                        Role = p.Character.PlayerInfo.IsImpostor ? PlayerRole.Impostor : PlayerRole.Crewmate,
                        LastMoveTime = DateTimeOffset.UtcNow
                    };
                }
            }

            // Start the stationary check loop
            _ = RunStationaryCheck(e.Game);
        }

        [EventListener]
        public void OnGameEnded(IGameEndedEvent e)
        {
            PluginState.RemoveGame(e.Game.Code.Code);
            _logger.LogInformation($"Game {e.Game.Code.Code} ended. State cleared.");
        }

        [EventListener]
        public void OnPlayerChat(IPlayerChatEvent e)
        {
            var gameState = PluginState.GetGame(e.Game.Code.Code);
            var playerId = e.PlayerControl.PlayerId;
            if (!gameState.Players.TryGetValue(playerId, out var state)) return;

            if (state.Role == PlayerRole.Schildwaechter && e.Message.Trim().ToLower() == "/s")
            {
                if (state.ShieldActive) return;
                if (state.ShieldUsesLeft <= 0) return;

                state.ShieldActivationQueued = true;
                _logger.LogInformation($"{e.PlayerControl.PlayerInfo.PlayerName} queued shield in {e.Game.Code.Code}.");

                e.Cancel = true;
            }
        }

        [EventListener]
        public void OnPlayerMovement(IPlayerMovementEvent e)
        {
            var gameState = PluginState.GetGame(e.Game.Code.Code);
            if (gameState.Players.TryGetValue(e.PlayerControl.PlayerId, out var state))
            {
                state.LastMoveTime = DateTimeOffset.UtcNow;
            }
        }

        [EventListener(EventPriority.High)]
        public async void OnPlayerMurder(IPlayerMurderEvent e)
        {
            var gameState = PluginState.GetGame(e.Game.Code.Code);
            var victimId = e.Victim.PlayerId;
            if (gameState.Players.TryGetValue(victimId, out var victimState) && victimState.ShieldActive)
            {
                e.Cancel = true;

                // Victim survives - Revert visual
                await RevertAppearance(e.Victim, victimState);

                // Notify Impostor privately
                var murdererClient = e.Game.Players.FirstOrDefault(p => p.Character.PlayerId == e.PlayerControl.PlayerId);
                if (murdererClient != null)
                {
                    await SendPrivateMessageAsync(e.Game, murdererClient, "Dein Angriff wurde durch einen Schild geblockt!");
                }

                await e.PlayerControl.SetKillCooldownAsync(0);

                _logger.LogInformation($"Shield blocked kill on {e.Victim.PlayerInfo.PlayerName} in {e.Game.Code.Code}");
            }
        }

        [EventListener]
        public void OnMeetingStarted(IMeetingStartedEvent e)
        {
            var gameState = PluginState.GetGame(e.Game.Code.Code);
            foreach (var player in e.Game.Players)
            {
                if (gameState.Players.TryGetValue(player.Character.PlayerId, out var state))
                {
                    if (state.IsTransformed)
                    {
                        _ = RevertAppearance(player.Character, state);
                    }
                    if (state.ShieldActive)
                    {
                         _ = RevertAppearance(player.Character, state);
                    }
                }
            }
        }

        [EventListener]
        public async void OnPlayerInteraction(IPlayerInteractionEvent e)
        {
            if (e.InteractionType == InteractionType.Sabotage)
            {
                var gameState = PluginState.GetGame(e.Game.Code.Code);
                var playerId = e.PlayerControl.PlayerId;
                if (gameState.Players.TryGetValue(playerId, out var state) && state.Role == PlayerRole.Illusionist)
                {
                    if (e.SystemType == SystemType.Communications)
                    {
                        e.Cancel = true;
                        await TriggerIllusionistAbility(e.Game, e.PlayerControl, state);

                        foreach (var player in e.Game.Players)
                        {
                            if (player.Character.PlayerInfo.IsImpostor)
                            {
                                await player.Character.SetSabotageCooldownAsync(0);
                            }
                        }
                    }
                }
            }
        }

        private async Task RunStationaryCheck(IGame game)
        {
            var gameCode = game.Code.Code;
            while (game.GameState == GameStates.Running)
            {
                try
                {
                    var gameState = PluginState.GetGame(gameCode);
                    foreach (var player in game.Players)
                    {
                        // Robust check: ensure player and character are valid and connected
                        if (player?.Character == null || player.Client == null) continue;

                        if (gameState.Players.TryGetValue(player.Character.PlayerId, out var state))
                        {
                            // 1. Activation logic
                            if (state.ShieldActivationQueued && !state.ShieldActive)
                            {
                                if ((DateTimeOffset.UtcNow - state.LastMoveTime).TotalSeconds >= 0.5)
                                {
                                    state.ShieldActivationQueued = false;
                                    state.ShieldActive = true;
                                    state.ShieldUsesLeft--;
                                    state.ShieldEndTime = DateTimeOffset.UtcNow.AddSeconds(5);

                                    state.OriginalName = player.Character.PlayerInfo.PlayerName;
                                    state.OriginalHatId = player.Character.PlayerInfo.HatId;

                                    await player.Character.SetNameAsync($"[SCHILD] {state.OriginalName}");
                                    await player.Character.SetHatAsync(27);

                                    _logger.LogInformation($"Shield activated for {state.OriginalName} in {gameCode}.");
                                }
                            }

                            // 2. Duration check (Schildwächter)
                            if (state.ShieldActive && DateTimeOffset.UtcNow >= state.ShieldEndTime)
                            {
                                await RevertAppearance(player.Character, state);
                                _logger.LogInformation($"Shield expired for {state.OriginalName} in {gameCode}.");
                            }

                            // 3. Duration check (Illusionist)
                            if (state.IsTransformed && DateTimeOffset.UtcNow >= state.TransformationEndTime)
                            {
                                await RevertAppearance(player.Character, state);
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, $"Error in RunStationaryCheck for game {gameCode}");
                }

                await Task.Delay(100);
            }
        }

        private async Task TriggerIllusionistAbility(IGame game, IPlayerControl illusionist, PlayerState state)
        {
            var crewmates = game.Players
                .Where(p => p.Character != null && !p.Character.PlayerInfo.IsImpostor && p.Character.PlayerInfo.IsDead == false)
                .Select(p => p.Character)
                .ToList();

            if (crewmates.Count == 0) return;

            var target = crewmates[Random.Next(crewmates.Count)];

            state.OriginalAppearance = new PlayerAppearance
            {
                Name = illusionist.PlayerInfo.PlayerName,
                Color = illusionist.PlayerInfo.Color,
                HatId = illusionist.PlayerInfo.HatId,
                SkinId = illusionist.PlayerInfo.SkinId,
                PetId = illusionist.PlayerInfo.PetId
            };

            await illusionist.SetNameAsync(target.PlayerInfo.PlayerName);
            await illusionist.SetColorAsync(target.PlayerInfo.Color);
            await illusionist.SetHatAsync(target.PlayerInfo.HatId);
            await illusionist.SetSkinAsync(target.PlayerInfo.SkinId);
            await illusionist.SetPetAsync(target.PlayerInfo.PetId);

            state.IsTransformed = true;
            state.TransformationEndTime = DateTimeOffset.UtcNow.AddSeconds(10);

            _logger.LogInformation($"{state.OriginalAppearance.Name} transformed into {target.PlayerInfo.PlayerName}");
        }

        private async Task RevertAppearance(IPlayerControl player, PlayerState state)
        {
            try
            {
                if (player == null) return;

                if (state.Role == PlayerRole.Schildwaechter && state.ShieldActive)
                {
                    await player.SetNameAsync(state.OriginalName);
                    await player.SetHatAsync(state.OriginalHatId);
                    state.ShieldActive = false;
                }
                else if (state.IsTransformed && state.OriginalAppearance != null)
                {
                    await player.SetNameAsync(state.OriginalAppearance.Name);
                    await player.SetColorAsync(state.OriginalAppearance.Color);
                    await player.SetHatAsync(state.OriginalAppearance.HatId);
                    await player.SetSkinAsync(state.OriginalAppearance.SkinId);
                    await player.SetPetAsync(state.OriginalAppearance.PetId);
                    state.IsTransformed = false;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to revert appearance for player.");
            }
        }

        private async Task SendPrivateMessageAsync(IGame game, IClientPlayer player, string message)
        {
            if (player?.Character == null || player.Client == null) return;

            var writer = game.StartRpc(player.Character.NetId, RpcCalls.Chat, player.Client.Id);
            writer.Write(message);
            await game.FinishRpcAsync(writer, player.Client.Id);
        }
    }
}
