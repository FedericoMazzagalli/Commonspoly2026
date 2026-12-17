using System;
using System.Collections.Generic;
using System.Linq;
using Commonspoly.Core.Domain;

namespace Commonspoly.Core.Rules
{
    public enum LandingResolutionKind
    {
        TurnCanAdvance,
        NeedsSituationCard,
        NeedsResourceDecision,
        NeedsBureaucracyDecision,
        NeedsCrowdfundingDecision,
        NeedsTragedyDecision,
        NoLandingTile
    }

    public sealed class LandingResolution
    {
        public bool Success;
        public string ErrorCode;
        public string Message;
        public string MessageKey;
        public string[] MessageArguments;
        public GameState State;
        public LandingResolutionKind Kind;
        public int? TileId;
        public List<int> TragedyCandidateTileIds = new List<int>();
    }

    /// <summary>Automatic tile-landing effects and decision boundaries ported from handleLandedTile.</summary>
    public static class TileLandingRules
    {
        public static LandingResolution Resolve(GameState source)
        {
            if (source == null) return Fail("STATE_NULL", "No hay partida cargada.", null);
            if (source.Phase != GamePhase.TileActionDecision)
                return Fail("INVALID_PHASE", "No hay una casilla pendiente de resolución.", source);
            var sourcePlayer = source.ActivePlayer;
            if (sourcePlayer == null)
                return Fail("ACTIVE_PLAYER_INVALID", "No hay participante activo.", source);
            var sourceTile = source.Tiles.FirstOrDefault(t => t.Id == sourcePlayer.Position);
            if (sourceTile == null)
                return new LandingResolution
                {
                    Success = true, State = source.DeepClone(), Kind = LandingResolutionKind.NoLandingTile,
                    Message = "No se encontró una casilla para la posición actual.",
                    MessageKey = "game.tile.no_landing",
                    MessageArguments = new string[0]
                };

            var next = source.DeepClone();
            var player = next.ActivePlayer;
            var tile = next.Tiles.First(t => t.Id == sourceTile.Id);

            if (tile.Category == TileCategory.Situation)
            {
                var draw = CardRuntimeRules.DrawSituationCard(next);
                if (!draw.Success) return Fail(draw.ErrorCode, draw.Message, source);
                return new LandingResolution
                {
                    Success = true, State = draw.State, Kind = LandingResolutionKind.NeedsSituationCard,
                    TileId = tile.Id,
                    Message = draw.Message,
                    MessageKey = draw.MessageKey,
                    MessageArguments = draw.MessageArguments
                };
            }

            if (tile.Category == TileCategory.Corner || tile.Category == TileCategory.Special)
            {
                switch (tile.SpecialType)
                {
                    case SpecialTileType.Start:
                        var startBonus = next.Ruleset != RulesetMode.Official && player.Id == "moha" ? 2 : 1;
                        player.Wellness += startBonus;
                        player.Legitimacy += 1;
                        return Auto(next, tile.Id, LandingResolutionKind.TurnCanAdvance,
                            "Descansa en SALIDA (+" + startBonus + " Bienestar, +1 Legitimidad).",
                            "game.tile.start",
                            startBonus.ToString(System.Globalization.CultureInfo.InvariantCulture));

                    case SpecialTileType.Bureaucracy:
                        return Decision(next, tile.Id, LandingResolutionKind.NeedsBureaucracyDecision,
                            "Debe resolverse la decisión de Burocracia.", "game.tile.bureaucracy_decision");

                    case SpecialTileType.Crowdfunding:
                        return Decision(next, tile.Id, LandingResolutionKind.NeedsCrowdfundingDecision,
                            "Debe resolverse la decisión de Crowdfunding.", "game.tile.crowdfunding_decision");

                    case SpecialTileType.Assembly:
                        player.Wellness = Math.Max(1, player.Wellness - 2);
                        player.Legitimacy += 2;
                        ReputationRules.ApplyDelta(player, 2, "Participación en Asamblea barrial", next.Round);
                        return Auto(next, tile.Id, LandingResolutionKind.TurnCanAdvance,
                            "Participó en la Asamblea barrial (-2 Bienestar, +2 Legitimidad, +2 Reputación Vecinal).",
                            "game.tile.assembly");

                    case SpecialTileType.Bank:
                        player.Wellness = Math.Max(1, player.Wellness - 6);
                        ReputationRules.ApplyDelta(player, -2, "Operación con Banca privada especulativa", next.Round);
                        return Auto(next, tile.Id, LandingResolutionKind.TurnCanAdvance,
                            "¡Cayó en el Banco privado! Pierde 6 Bienestar y -2 Reputación Vecinal.",
                            "game.tile.bank");

                    case SpecialTileType.Casino:
                        player.Legitimacy = Math.Max(0, player.Legitimacy - 6);
                        ReputationRules.ApplyDelta(player, -2, "Apuesta individual en Casino", next.Round);
                        return Auto(next, tile.Id, LandingResolutionKind.TurnCanAdvance,
                            "¡Cayó en el Casino! Pierde 6 Legitimidad y -2 Reputación Vecinal.",
                            "game.tile.casino");

                    case SpecialTileType.DetentionCenter:
                        player.IsDetained = true;
                        player.DetentionRoundsLeft = 1;
                        return Auto(next, tile.Id, LandingResolutionKind.TurnCanAdvance,
                            "Retenido en el Centro de Detención durante 1 ronda.",
                            "game.tile.detention");

                    case SpecialTileType.TragedyOfCommons:
                        var candidates = next.Tiles
                            .Where(t => t.State == GoodState.Common && t.Category != TileCategory.InalienableCommon)
                            .Select(t => t.Id).ToList();
                        if (candidates.Count == 0)
                            return Auto(next, tile.Id, LandingResolutionKind.TurnCanAdvance,
                                "Tragedia de los Comunes: no había bienes comunes que sacrificar.",
                                "game.tile.tragedy.empty");
                        return new LandingResolution
                        {
                            Success = true, State = next, Kind = LandingResolutionKind.NeedsTragedyDecision,
                            TileId = tile.Id, TragedyCandidateTileIds = candidates,
                            Message = "La asamblea debe consensuar hasta tres bienes comunes para privatizar.",
                            MessageKey = "game.tile.tragedy.decision",
                            MessageArguments = new string[0]
                        };

                    default:
                        return Auto(next, tile.Id, LandingResolutionKind.TurnCanAdvance,
                            "La casilla especial no requiere otra acción.");
                }
            }

            if (tile.Category == TileCategory.InalienableCommon)
            {
                player.Wellness += 2;
                player.Legitimacy += 2;
                return Auto(next, tile.Id, LandingResolutionKind.TurnCanAdvance,
                    "Visita el espacio común inalienable (+2 Bienestar, +2 Legitimidad).",
                    "game.tile.inalienable");
            }

            if (tile.Category == TileCategory.Resource || tile.Category == TileCategory.AgoraEntry)
            {
                if (tile.State == GoodState.Common)
                {
                    var reward = ResourceActionRules.GetEffectiveResourceReward(tile, player, 2, 2, next);
                    player.Wellness += reward.Wellness;
                    player.Legitimacy += reward.Legitimacy;
                    return Auto(next, tile.Id, LandingResolutionKind.TurnCanAdvance,
                        "Disfruta del bien común \"" + tile.DisplayName + "\" (+" +
                        reward.Wellness + " Bienestar, +" + reward.Legitimacy + " Legitimidad).",
                        "game.tile.common_resource",
                        tile.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        reward.Wellness.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        reward.Legitimacy.ToString(System.Globalization.CultureInfo.InvariantCulture));
                }
                return Decision(next, tile.Id, LandingResolutionKind.NeedsResourceDecision,
                    "El bien está " + (tile.State == GoodState.Private ? "Privado" : "Público") +
                    ": el participante puede desbloquearlo o pasar.",
                    "game.tile.resource_decision", tile.State.ToString());
            }

            return Auto(next, tile.Id, LandingResolutionKind.TurnCanAdvance,
                "La casilla no requiere una decisión adicional.", "game.tile.default");
        }

        public static LandingResolution ResolveTragedy(GameState source, IReadOnlyCollection<int> selectedTileIds)
        {
            if (source == null) return Fail("STATE_NULL", "No hay partida cargada.", null);
            if (source.Phase != GamePhase.TileActionDecision)
                return Fail("INVALID_PHASE", "No hay una decisión de Tragedia pendiente.", source);
            if (selectedTileIds == null)
                return Fail("INVALID_TRAGEDY_SELECTION", "La selección de bienes no puede ser nula.", source);

            var activePlayer = source.ActivePlayer;
            if (activePlayer == null)
                return Fail("ACTIVE_PLAYER_INVALID", "No hay participante activo.", source);
            var landedTile = source.Tiles.FirstOrDefault(t => t.Id == activePlayer.Position);
            if (landedTile == null || landedTile.SpecialType != SpecialTileType.TragedyOfCommons)
                return Fail("NOT_ON_TRAGEDY_TILE", "El participante no está resolviendo la Tragedia de los Comunes.", source);

            var candidateIds = new HashSet<int>(source.Tiles
                .Where(t => t.State == GoodState.Common && t.Category != TileCategory.InalienableCommon)
                .Select(t => t.Id));
            if (candidateIds.Count == 0)
                return Fail("NO_TRAGEDY_TARGETS", "No quedan bienes comunes elegibles para privatizar.", source);
            var selectedIds = new HashSet<int>(selectedTileIds);
            var requiredCount = Math.Min(3, candidateIds.Count);

            // The original vote modal requires exactly three goods, or every available
            // candidate when fewer than three remain. Duplicate IDs are not a valid vote.
            if (selectedIds.Count != selectedTileIds.Count || selectedIds.Count != requiredCount)
                return Fail("INVALID_TRAGEDY_SELECTION",
                    "La asamblea debe seleccionar exactamente " + requiredCount + " bienes comunes.", source);
            if (selectedIds.Any(id => !candidateIds.Contains(id)))
                return Fail("INVALID_TRAGEDY_TARGET", "Sólo pueden seleccionarse bienes comunes no inalienables.", source);

            var next = source.DeepClone();
            var changed = 0;
            foreach (var tile in next.Tiles)
            {
                if (!selectedIds.Contains(tile.Id))
                    continue;
                tile.State = GoodState.Private;
                tile.HasExplicitState = true;
                tile.TransformedById = "tragedy";
                tile.TransformedByName = "Tragedia de los Comunes";
                tile.TransformedAtRound = next.Round;
                changed++;
            }
            return new LandingResolution
            {
                Success = true,
                State = next,
                Kind = LandingResolutionKind.TurnCanAdvance,
                Message = "La Tragedia privatizó " + changed + " bienes seleccionados.",
                MessageKey = "game.tragedy.privatized",
                MessageArguments = new[]
                {
                    changed.ToString(System.Globalization.CultureInfo.InvariantCulture)
                }
            };
        }

        public static ResourceActionResult ResolveBureaucracy(GameState source, int tileId)
        {
            if (source == null) return ResourceFail("STATE_NULL", "No hay partida cargada.", null);
            if (source.Phase != GamePhase.TileActionDecision)
                return ResourceFail("INVALID_PHASE", "No hay una decisión de Burocracia pendiente.", source);
            var playerSource = source.ActivePlayer;
            if (playerSource == null) return ResourceFail("ACTIVE_PLAYER_INVALID", "No hay participante activo.", source);
            var decisionTile = source.Tiles.FirstOrDefault(t => t.Id == playerSource.Position);
            if (decisionTile == null || decisionTile.SpecialType != SpecialTileType.Bureaucracy)
                return ResourceFail("INVALID_BUREAUCRACY_CONTEXT", "La decisión sólo puede resolverse al caer en Burocracia.", source);
            var cost = ReputationRules.GetEffectiveBureaucracyCost(playerSource, source.Ruleset);
            if (playerSource.Wellness <= cost)
                return ResourceFail("INSUFFICIENT_WELLNESS", "Burocracia exige disponer de más Bienestar que el coste.", source);

            var sourceTile = source.Tiles.FirstOrDefault(t => t.Id == tileId);
            if (sourceTile == null || sourceTile.State != GoodState.Private ||
                (sourceTile.Category != TileCategory.Resource && sourceTile.Category != TileCategory.AgoraEntry))
                return ResourceFail("INVALID_BUREAUCRACY_TARGET", "Debe elegirse un bien privado transformable.", source);

            var next = source.DeepClone();
            var player = next.ActivePlayer;
            var tile = next.Tiles.First(t => t.Id == tileId);
            player.Wellness -= cost;
            ReputationRules.ApplyDelta(player, 2, "Gestión pública de " + tile.DisplayName + " en Burocracia", next.Round);
            tile.State = GoodState.Public;
            tile.HasExplicitState = true;
            tile.TransformedById = player.Id;
            tile.TransformedByName = player.Name;
            tile.TransformedAtRound = next.Round;

            return new ResourceActionResult
            {
                Success = true,
                State = next,
                TileId = tile.Id,
                NewTileState = GoodState.Public,
                WellnessCost = cost,
                ReputationDelta = 2,
                Message = player.Name + " transformó " + tile.DisplayName + " en bien público por " + cost + " Bienestar.",
                MessageKey = "game.resource.publicized",
                MessageArguments = new[]
                {
                    player.Name,
                    tile.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    cost.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    string.Empty
                }
            };
        }

        public static ResourceActionResult ResolveCrowdfunding(GameState source, string recipientId, int amount)
        {
            if (source == null) return ResourceFail("STATE_NULL", "No hay partida cargada.", null);
            if (source.Phase != GamePhase.TileActionDecision)
                return ResourceFail("INVALID_PHASE", "No hay una decisión de Crowdfunding pendiente.", source);
            var donorSource = source.ActivePlayer;
            if (donorSource == null)
                return ResourceFail("ACTIVE_PLAYER_INVALID", "No hay participante donante activo.", source);
            var decisionTile = source.Tiles.FirstOrDefault(t => t.Id == donorSource.Position);
            if (decisionTile == null || decisionTile.SpecialType != SpecialTileType.Crowdfunding)
                return ResourceFail("INVALID_CROWDFUNDING_CONTEXT", "La donación sólo puede resolverse al caer en Crowdfunding.", source);
            if (amount < 1 || amount > 3)
                return ResourceFail("INVALID_AMOUNT", "Crowdfunding permite donar entre 1 y 3 puntos.", source);
            var recipientSource = source.Players.FirstOrDefault(p => p.Id == recipientId);
            if (donorSource == null || recipientSource == null || donorSource.Id == recipientSource.Id)
                return ResourceFail("INVALID_RECIPIENT", "Debe elegirse otra persona participante.", source);
            if (donorSource.Wellness <= amount)
                return ResourceFail("INSUFFICIENT_WELLNESS", "El donante debe conservar al menos 1 Bienestar.", source);

            var next = source.DeepClone();
            var donor = next.ActivePlayer;
            var recipient = next.Players.First(p => p.Id == recipientId);
            donor.Wellness -= amount;
            recipient.Wellness += amount;
            donor.Legitimacy += amount * 2;
            var reputationGain = 1 + amount;
            ReputationRules.ApplyDelta(donor, reputationGain,
                "Donación solidaria a " + recipient.Name + " en Crowdfunding", next.Round);

            return new ResourceActionResult
            {
                Success = true,
                State = next,
                WellnessCost = amount,
                WellnessReward = amount,
                LegitimacyReward = amount * 2,
                ReputationDelta = reputationGain,
                Message = donor.Name + " donó " + amount + " Bienestar a " + recipient.Name +
                    " en Crowdfunding (+" + (amount * 2) + " Legitimidad, +" + reputationGain + " Reputación Vecinal).",
                MessageKey = "game.crowdfunding.donation",
                MessageArguments = new[]
                {
                    donor.Name,
                    amount.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    recipient.Name,
                    (amount * 2).ToString(System.Globalization.CultureInfo.InvariantCulture),
                    reputationGain.ToString(System.Globalization.CultureInfo.InvariantCulture)
                }
            };
        }

        private static LandingResolution Auto(
            GameState state, int tileId, LandingResolutionKind kind, string message,
            string messageKey = null, params string[] messageArguments)
            => new LandingResolution
            {
                Success = true, State = state, TileId = tileId, Kind = kind, Message = message,
                MessageKey = messageKey, MessageArguments = messageArguments
            };

        private static LandingResolution Decision(
            GameState state, int tileId, LandingResolutionKind kind, string message,
            string messageKey = null, params string[] messageArguments)
            => new LandingResolution
            {
                Success = true, State = state, TileId = tileId, Kind = kind, Message = message,
                MessageKey = messageKey, MessageArguments = messageArguments
            };

        private static LandingResolution Fail(string code, string message, GameState state)
            => new LandingResolution { Success = false, ErrorCode = code, Message = message, State = state };

        private static ResourceActionResult ResourceFail(string code, string message, GameState state)
            => new ResourceActionResult { Success = false, ErrorCode = code, Message = message, State = state };
    }
}
