using System;
using System.Globalization;
using System.Linq;
using Commonspoly.Core.Domain;

namespace Commonspoly.Core.Rules
{
    public sealed class ResourceActionResult
    {
        public bool Success;
        public string ErrorCode;
        public string Message;
        public string MessageKey;
        public string[] MessageArguments;
        public GameState State;
        public int? TileId;
        public GoodState? NewTileState;
        public int WellnessCost;
        public int WellnessReward;
        public int LegitimacyReward;
        public int ReputationDelta;
        public bool GameOver;
        public GameResult GameResult;
    }

    public sealed class UnlockCostBreakdown
    {
        public int SkillPoints;
        public int BaseCost;
        public int CrisisDelta;
        public int WeatherDelta;
        public int ReputationDelta;
        public int CharacterBonusDelta;
        public int EffectiveCost;
    }

    public static class ResourceActionRules
    {
        public static int GetSkill(PlayerState player, GoodType? type)
        {
            if (player == null || !type.HasValue) return 0;
            switch (type.Value)
            {
                case GoodType.Health: return player.Care;
                case GoodType.Urban: return player.Occupy;
                case GoodType.Knowledge: return player.Share;
                case GoodType.Environment: return player.Regenerate;
                default: return 0;
            }
        }

        public static UnlockCostBreakdown GetEffectiveUnlockCost(
            BoardTile tile, PlayerState player, RulesetMode ruleset,
            int crisisDelta = 0, int weatherDelta = 0)
        {
            var skill = GetSkill(player, tile == null ? (GoodType?)null : tile.GoodType);
            var baseCost = Math.Max(0, 10 - skill);
            if (ruleset == RulesetMode.Official)
                return new UnlockCostBreakdown
                {
                    SkillPoints = skill, BaseCost = baseCost, EffectiveCost = baseCost
                };

            var rawCrisisDelta = crisisDelta;
            var characterBonus = 0;
            if (player != null && player.Id == "temple" && rawCrisisDelta > 0)
            {
                rawCrisisDelta = Math.Max(0, rawCrisisDelta - 1);
                characterBonus -= 1;
            }

            if (player != null && tile != null && tile.GoodType.HasValue)
            {
                var type = tile.GoodType.Value;
                if ((player.Id == "carolina" && type == GoodType.Health) ||
                    (player.Id == "chelsea" && type == GoodType.Knowledge) ||
                    ((player.Id == "moha" || player.Id == "prafulla") && type == GoodType.Urban) ||
                    ((player.Id == "whina" || player.Id == "yayo") && type == GoodType.Environment))
                    characterBonus -= 1;
            }

            var reputationDelta = player == null ? 0 : ReputationRules.GetProfile(player).TransactionCostDelta;
            var nonTempleBonus = player != null && player.Id == "temple" ? 0 : characterBonus;
            var effective = Math.Max(0, baseCost + rawCrisisDelta + weatherDelta + reputationDelta + nonTempleBonus);
            return new UnlockCostBreakdown
            {
                SkillPoints = skill,
                BaseCost = baseCost,
                CrisisDelta = crisisDelta > 0 && player != null && player.Id == "temple" ? rawCrisisDelta : crisisDelta,
                WeatherDelta = weatherDelta,
                ReputationDelta = reputationDelta,
                CharacterBonusDelta = characterBonus,
                EffectiveCost = effective
            };
        }

        public static UnlockCostBreakdown GetEffectiveUnlockCost(
            BoardTile tile, PlayerState player, GameState state)
        {
            if (state == null)
                return GetEffectiveUnlockCost(tile, player, RulesetMode.Official);
            var crisisDelta = CrisisRules.AffectsTile(tile, state.ActiveCrisis)
                ? state.ActiveCrisis.UnlockCostDelta : 0;
            var weatherDelta = DynamicWeatherRules.AffectsTile(tile, state.ActiveWeatherEvent)
                ? state.ActiveWeatherEvent.UnlockCostDelta : 0;
            return GetEffectiveUnlockCost(tile, player, state.Ruleset, crisisDelta, weatherDelta);
        }

        public static ResourceActionResult UnlockCurrentTile(GameState source)
        {
            if (source == null) return Fail("STATE_NULL", "No hay partida cargada.", null);
            if (source.Phase != GamePhase.TileActionDecision)
                return Fail("INVALID_PHASE", "No hay una decisión de casilla pendiente.", source);
            var active = source.ActivePlayer;
            if (active == null) return Fail("ACTIVE_PLAYER_INVALID", "No hay participante activo.", source);
            var sourceTile = source.Tiles.FirstOrDefault(t => t.Id == active.Position);
            if (sourceTile == null ||
                (sourceTile.Category != TileCategory.Resource && sourceTile.Category != TileCategory.AgoraEntry) ||
                !sourceTile.GoodType.HasValue)
                return Fail("NOT_TRANSFORMABLE", "La casilla actual no es un bien transformable.", source);
            if (sourceTile.State != GoodState.Private && sourceTile.State != GoodState.Public)
                return Fail("ALREADY_COMMON", "El bien ya está en estado Común.", source);

            var cost = GetEffectiveUnlockCost(sourceTile, active, source);
            if (active.Wellness < cost.EffectiveCost)
                return Fail("INSUFFICIENT_WELLNESS", "No hay suficiente Bienestar para desprivatizar este bien.", source);

            var next = source.DeepClone();
            var player = next.ActivePlayer;
            var tile = next.Tiles.First(t => t.Id == sourceTile.Id);
            var nextState = tile.State == GoodState.Private ? GoodState.Public : GoodState.Common;
            player.Wellness = Math.Max(0, player.Wellness - cost.EffectiveCost);

            var bonusNote = string.Empty;
            var bonusMessageKey = string.Empty;
            if (nextState == GoodState.Common)
            {
                if (player.Id == "matsuko")
                {
                    player.Legitimacy += 1;
                    bonusNote = " (+1 Legitimidad: Agitación Cultural)";
                    bonusMessageKey = "session.status.bonus.cultural";
                }
                else if (player.Id == "whina" &&
                         (tile.GoodType == GoodType.Health || tile.GoodType == GoodType.Environment))
                {
                    player.Legitimacy += 1;
                    bonusNote = " (+1 Legitimidad: Sabiduría Ancestral)";
                    bonusMessageKey = "session.status.bonus.ancestral";
                }
                else if (player.Id == "yayo" && tile.GoodType == GoodType.Environment)
                {
                    player.Wellness += 1;
                    bonusNote = " (+1 Bienestar: Economía Ecofeminista)";
                    bonusMessageKey = "session.status.bonus.ecofeminist";
                }
            }

            var reputationDelta = nextState == GoodState.Common ? 3 : 2;
            ReputationRules.ApplyDelta(player, reputationDelta,
                nextState == GoodState.Common ? "Comunalizó " + tile.DisplayName : "Desprivatizó " + tile.DisplayName + " a Público",
                next.Round);

            tile.State = nextState;
            tile.HasExplicitState = true;
            tile.TransformedById = player.Id;
            tile.TransformedByName = player.Name;
            tile.TransformedAtRound = next.Round;

            var ending = GameEndRules.Evaluate(next, next.Round);
            next = ending.State;

            return new ResourceActionResult
            {
                Success = true,
                GameOver = ending.IsGameOver,
                GameResult = ending.Result,
                Message = player.Name + " transformó \"" + tile.DisplayName + "\" en " +
                    (nextState == GoodState.Common ? "Bien Común" : "Bien Público") +
                    " por " + cost.EffectiveCost + " Bienestar." + bonusNote,
                MessageKey = nextState == GoodState.Common ? "game.resource.commonized" : "game.resource.publicized",
                MessageArguments = new[]
                {
                    player.Name,
                    tile.Id.ToString(CultureInfo.InvariantCulture),
                    cost.EffectiveCost.ToString(CultureInfo.InvariantCulture),
                    bonusMessageKey
                },
                State = next,
                TileId = tile.Id,
                NewTileState = nextState,
                WellnessCost = cost.EffectiveCost,
                ReputationDelta = reputationDelta
            };
        }

        public static ResourceActionResult PassCurrentTile(GameState source)
        {
            if (source == null) return Fail("STATE_NULL", "No hay partida cargada.", null);
            if (source.Phase != GamePhase.TileActionDecision)
                return Fail("INVALID_PHASE", "No hay una decisión de casilla pendiente.", source);
            var active = source.ActivePlayer;
            if (active == null) return Fail("ACTIVE_PLAYER_INVALID", "No hay participante activo.", source);
            var sourceTile = source.Tiles.FirstOrDefault(t => t.Id == active.Position);
            var canTransform = sourceTile != null &&
                (sourceTile.Category == TileCategory.Resource || sourceTile.Category == TileCategory.AgoraEntry) &&
                (sourceTile.State == GoodState.Private || sourceTile.State == GoodState.Public);
            var cost = canTransform
                ? GetEffectiveUnlockCost(sourceTile, active, source).EffectiveCost
                : int.MaxValue;
            var passedDespiteFunds = canTransform && (active.Controller == ControllerType.Bot
                ? active.Wellness > cost
                : active.Wellness >= cost);

            var next = source.DeepClone();
            var player = next.ActivePlayer;
            var tile = sourceTile == null ? null : next.Tiles.FirstOrDefault(t => t.Id == sourceTile.Id);
            var wellnessReward = 0;
            var legitimacyReward = 0;
            var reputationDelta = 0;

            if (tile != null && tile.State == GoodState.Public)
            {
                var reward = GetEffectiveResourceReward(tile, player, 1, 1, next);
                wellnessReward = reward.Wellness;
                legitimacyReward = reward.Legitimacy;
                player.Wellness += wellnessReward;
                player.Legitimacy += legitimacyReward;
                if (passedDespiteFunds)
                {
                    reputationDelta = -2;
                    ReputationRules.ApplyDelta(player, reputationDelta,
                        "Cobró renta individual en " + tile.DisplayName + " pudiendo comunalizar", next.Round);
                }
            }
            else if (passedDespiteFunds && tile != null)
            {
                reputationDelta = -1;
                ReputationRules.ApplyDelta(player, reputationDelta,
                    "Evitó desprivatizar " + tile.DisplayName + " teniendo recursos", next.Round);
            }

            return new ResourceActionResult
            {
                Success = true,
                Message = "Decisión de pasar registrada.",
                MessageKey = "game.resource.pass_registered",
                MessageArguments = new string[0],
                State = next,
                TileId = tile == null ? (int?)null : tile.Id,
                WellnessReward = wellnessReward,
                LegitimacyReward = legitimacyReward,
                ReputationDelta = reputationDelta
            };
        }

        public static (int Wellness, int Legitimacy) GetEffectiveResourceReward(
            BoardTile tile, PlayerState player, int baseWellness, int baseLegitimacy, RulesetMode ruleset,
            int crisisDelta = 0, int weatherDelta = 0)
        {
            if (ruleset == RulesetMode.Official)
                return (Math.Max(1, baseWellness), Math.Max(1, baseLegitimacy));

            var extraWellness = player != null && tile != null && player.Id == "prafulla" && tile.State == GoodState.Public ? 1 : 0;
            var extraLegitimacy = player != null && tile != null && player.Id == "chelsea" && tile.GoodType == GoodType.Knowledge ? 1 : 0;
            return (
                Math.Max(1, baseWellness + crisisDelta + weatherDelta + extraWellness),
                Math.Max(1, baseLegitimacy + (crisisDelta > 0 ? 1 : 0) + (weatherDelta > 0 ? 1 : 0) + extraLegitimacy)
            );
        }

        public static (int Wellness, int Legitimacy) GetEffectiveResourceReward(
            BoardTile tile, PlayerState player, int baseWellness, int baseLegitimacy, GameState state)
        {
            if (state == null)
                return GetEffectiveResourceReward(tile, player, baseWellness, baseLegitimacy, RulesetMode.Official);
            var crisisDelta = CrisisRules.AffectsTile(tile, state.ActiveCrisis)
                ? state.ActiveCrisis.CommonYieldDelta : 0;
            var weatherDelta = DynamicWeatherRules.AffectsTile(tile, state.ActiveWeatherEvent)
                ? state.ActiveWeatherEvent.ResourceYieldDelta : 0;
            return GetEffectiveResourceReward(
                tile, player, baseWellness, baseLegitimacy, state.Ruleset, crisisDelta, weatherDelta);
        }

        private static ResourceActionResult Fail(string code, string message, GameState state)
        {
            return new ResourceActionResult { Success = false, ErrorCode = code, Message = message, State = state };
        }
    }
}
