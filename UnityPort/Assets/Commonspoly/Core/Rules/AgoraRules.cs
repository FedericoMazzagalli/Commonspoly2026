using System;
using System.Linq;
using Commonspoly.Core.Domain;

namespace Commonspoly.Core.Rules
{
    public static class AgoraRules
    {
        private static readonly GoodType[] Categories =
        {
            GoodType.Health, GoodType.Urban, GoodType.Knowledge, GoodType.Environment
        };

        private static readonly int[] ExitCorners = { 0, 10, 20, 30 };

        /// <summary>
        /// Resolves arrival after a pawn reaches Agora Central.
        /// Below the three-person threshold, the arrival ends the active player's turn.
        /// At three people, the full table assembles and must choose a category to common.
        /// </summary>
        public static RuleResult ResolveArrival(GameState source)
        {
            if (source == null) return RuleResult.Fail("STATE_NULL", "No hay partida cargada.", null);
            if (source.Phase != GamePhase.AgoraCouncil)
                return RuleResult.Fail("INVALID_PHASE", "No hay una entrada al Ágora pendiente.", source);
            if (source.ActivePlayer == null || !source.ActivePlayer.InAgora || source.ActivePlayer.Position != 100)
                return RuleResult.Fail("ACTIVE_PLAYER_NOT_IN_AGORA", "La persona activa no está en el Ágora Central.", source);

            var totalLegitimacy = source.Players.Sum(p => p.Legitimacy);
            var required = source.Players.Count * 10;
            if (totalLegitimacy < required)
                return RuleResult.Fail("INSUFFICIENT_COLLECTIVE_LEGITIMACY",
                    "La legitimidad colectiva es insuficiente (" + totalLegitimacy + "/" + required + ").", source);

            var next = source.DeepClone();
            var insideCount = next.Players.Count(p => p.InAgora || p.Position == 100);
            if (insideCount >= 3)
            {
                foreach (var player in next.Players)
                {
                    player.Position = 100;
                    player.InAgora = true;
                    if (player.RoundsInAgora <= 0) player.RoundsInAgora = 1;
                }
                next.PendingAgoraVote = true;
                next.Phase = GamePhase.AgoraCouncil;
                return RuleResult.Ok(
                    "¡Insurrección colectiva! Tres participantes alcanzaron el Ágora; toda la comunidad se reúne para elegir qué categoría comunalizar.",
                    next, "game.agora.assembly_started");
            }

            next.ActivePlayer.InAgora = true;
            next.ActivePlayer.Position = 100;
            next.ActivePlayer.RoundsInAgora = Math.Max(1, next.ActivePlayer.RoundsInAgora);
            next.Phase = GamePhase.TileActionDecision;
            return TurnCycleRules.AdvancePlayer(next);
        }


        /// <summary>Allows any active participant in the Agora to sustain the assembly instead of exiting.</summary>
        public static RuleResult StayInAgora(GameState source)
        {
            if (source == null) return RuleResult.Fail("STATE_NULL", "No hay partida cargada.", null);
            if (source.Phase != GamePhase.PlayerTurnReady)
                return RuleResult.Fail("INVALID_PHASE", "No corresponde permanecer en el Ágora durante esta fase.", source);
            var active = source.ActivePlayer;
            if (active == null || !active.InAgora || active.Position != 100)
                return RuleResult.Fail("ACTIVE_PLAYER_NOT_IN_AGORA", "La persona activa no está en el Ágora Central.", source);

            var next = source.DeepClone();
            var player = next.ActivePlayer;
            player.Wellness = System.Math.Max(1, player.Wellness - 1);
            player.RoundsInAgora += 1;
            ReputationRules.ApplyDelta(player, 1, "Sostuvo el Ágora esperando refuerzos", next.Round,
                "reputation.reason.agora_stay", new string[0]);

            var advance = TurnCycleRules.AdvancePlayer(next);
            if (!advance.Success) return advance;
            return RuleResult.Ok(
                player.Name + " mantiene la asamblea en el Ágora (-1 Bienestar, +1 Reputación Vecinal, ronda " +
                player.RoundsInAgora + ").",
                advance.State, "game.agora.stay", player.Name,
                player.RoundsInAgora.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// Applies the original bot shortcut check before its die roll. Official mode only
        /// permits it from an Agora access column; Expanded mode permits any board position.
        /// </summary>
        public static RuleResult TryBotShortcut(GameState source)
        {
            if (source == null) return RuleResult.Fail("STATE_NULL", "No hay partida cargada.", null);
            if (source.Phase != GamePhase.PlayerTurnReady || source.ActivePlayer == null ||
                source.ActivePlayer.Controller != ControllerType.Bot)
                return RuleResult.Fail("INVALID_BOT_TURN", "No hay un turno de bot activo.", source);

            var player = source.ActivePlayer;
            var totalLegitimacy = source.Players.Sum(p => p.Legitimacy);
            var requiredLegitimacy = source.Players.Count * 10;
            var nonCommonRemaining = source.Tiles.Any(t =>
                (t.Category == TileCategory.Resource || t.Category == TileCategory.AgoraEntry) &&
                t.State != GoodState.Common);
            var someoneAlreadyInAgora = source.Players.Any(p => p.InAgora);
            var canShortcutAgora = source.Ruleset != RulesetMode.Official ||
                                   BoardInitializationRules.IsAgoraEntryOrColumnTile(player.Position);

            if (!canShortcutAgora || player.InAgora || player.IsDetained ||
                !nonCommonRemaining || totalLegitimacy < requiredLegitimacy ||
                (!someoneAlreadyInAgora && source.Round < 4))
                return RuleResult.Fail("BOT_SHORTCUT_NOT_AVAILABLE", "El bot todavía no cumple las condiciones para entrar al Ágora.", source);

            var next = source.DeepClone();
            next.ActivePlayer.Position = 100;
            next.ActivePlayer.InAgora = true;
            next.ActivePlayer.RoundsInAgora = 1;
            next.Phase = GamePhase.AgoraCouncil;
            return ResolveArrival(next);
        }

        /// <summary>
        /// Resolves the original online "TRY_AGORA" action: the active participant
        /// enters the central Agora when the collective legitimacy and access rules allow it.
        /// </summary>
        public static RuleResult TryEnterAgora(GameState source)
        {
            if (source == null) return RuleResult.Fail("STATE_NULL", "No hay partida cargada.", null);
            if (source.Phase != GamePhase.PlayerTurnReady || source.ActivePlayer == null)
                return RuleResult.Fail("INVALID_PHASE", "No hay un turno listo para entrar al Ágora.", source);

            var player = source.ActivePlayer;
            if (player.IsDetained)
                return RuleResult.Fail("PLAYER_DETAINED", "Una persona detenida no puede entrar al Ágora.", source);
            if (player.InAgora || player.Position == 100)
                return RuleResult.Fail("PLAYER_ALREADY_IN_AGORA", "La persona ya está en el Ágora Central.", source);

            var totalLegitimacy = source.Players.Sum(p => p.Legitimacy);
            var requiredLegitimacy = source.Players.Count * 10;
            if (totalLegitimacy < requiredLegitimacy)
                return RuleResult.Fail("INSUFFICIENT_COLLECTIVE_LEGITIMACY",
                    "La legitimidad colectiva es insuficiente (" + totalLegitimacy + "/" + requiredLegitimacy + ").", source);

            if (source.Ruleset == RulesetMode.Official &&
                !BoardInitializationRules.IsAgoraEntryOrColumnTile(player.Position))
                return RuleResult.Fail("NOT_AGORA_ACCESS_TILE",
                    "En las reglas oficiales hay que alcanzar una casilla de acceso al Ágora.", source);

            var hasNonCommonGoods = source.Tiles.Any(t =>
                (t.Category == TileCategory.Resource || t.Category == TileCategory.AgoraEntry) &&
                t.State != GoodState.Common);
            var someoneAlreadyInside = source.Players.Any(p => p.InAgora || p.Position == 100);
            if (!hasNonCommonGoods || (!someoneAlreadyInside && source.Round < 4))
                return RuleResult.Fail("AGORA_SHORTCUT_NOT_AVAILABLE",
                    "Todavía no se cumplen las condiciones colectivas para entrar al Ágora.", source);

            var next = source.DeepClone();
            next.ActivePlayer.Position = 100;
            next.ActivePlayer.InAgora = true;
            next.ActivePlayer.RoundsInAgora = 1;

            var insideCount = next.Players.Count(p => p.InAgora || p.Position == 100);
            if (insideCount >= 3)
            {
                foreach (var participant in next.Players)
                {
                    participant.Position = 100;
                    participant.InAgora = true;
                }
                next.PendingAgoraVote = true;
                next.Phase = GamePhase.AgoraCouncil;
                return RuleResult.Ok(
                    "¡Insurrección colectiva! Tres participantes alcanzaron el Ágora; la comunidad puede elegir qué categoría comunalizar.",
                    next, "game.agora.assembly_started");
            }

            return TurnCycleRules.AdvancePlayer(next);
        }

        /// <summary>Chooses the category with the most not-yet-common goods; ties keep the first source order.</summary>
        public static GoodType ChooseBestCategory(GameState state)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            var best = GoodType.Health;
            var bestCount = -1;
            foreach (var category in Categories)
            {
                var count = state.Tiles.Count(t => t.GoodType == category && t.State != GoodState.Common);
                if (count > bestCount)
                {
                    best = category;
                    bestCount = count;
                }
            }
            return best;
        }

        /// <summary>Collectivizes every good in the selected category and returns players to perimeter exits.</summary>
        public static RuleResult ExecuteInsurrection(GameState source, GoodType category)
        {
            if (source == null) return RuleResult.Fail("STATE_NULL", "No hay partida cargada.", null);
            if (source.Phase != GamePhase.AgoraCouncil || !source.PendingAgoraVote)
                return RuleResult.Fail("NO_AGORA_VOTE_PENDING", "No hay una votación del Ágora pendiente.", source);
            if (!Enum.IsDefined(typeof(GoodType), category))
                return RuleResult.Fail("INVALID_GOOD_CATEGORY", "La categoría seleccionada no existe.", source);

            var next = source.DeepClone();
            var convertedCount = 0;
            foreach (var tile in next.Tiles)
            {
                if (tile.GoodType != category || tile.State == GoodState.Common) continue;
                tile.State = GoodState.Common;
                tile.HasExplicitState = true;
                tile.TransformedById = "agora_assembly";
                tile.TransformedByName = "Ágora Asamblearia";
                tile.TransformedAtRound = next.Round;
                convertedCount++;
            }

            for (var i = 0; i < next.Players.Count; i++)
            {
                var player = next.Players[i];
                player.InAgora = false;
                player.RoundsInAgora = 0;
                player.Position = ExitCorners[i % ExitCorners.Length];
                ReputationRules.ApplyDelta(player, 3,
                    "Insurrección colectiva en el Ágora Central", next.Round,
                    "reputation.reason.agora_insurrection", new string[0]);
            }

            next.PendingAgoraVote = false;
            next.Phase = GamePhase.TileActionDecision;

            var ending = GameEndRules.Evaluate(next, next.Round);
            if (ending.IsGameOver)
                return RuleResult.Ok(ending.State.ResultDetails, ending.State);

            var advance = TurnCycleRules.AdvancePlayer(next);
            if (!advance.Success) return advance;
            return RuleResult.Ok(
                "¡Voto colectivo triunfante! Se comunalizaron " + convertedCount +
                " bienes de la categoría " + category + ". Toda la comunidad salió del Ágora con +3 Reputación Vecinal.",
                advance.State, "game.agora.insurrection",
                convertedCount.ToString(System.Globalization.CultureInfo.InvariantCulture),
                category.ToString());
        }
    }
}
