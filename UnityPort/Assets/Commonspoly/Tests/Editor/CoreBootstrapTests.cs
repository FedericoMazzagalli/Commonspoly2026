using System.Linq;
using Commonspoly.Core.Data;
using Commonspoly.Core.Domain;
using Commonspoly.Core.Randomness;
using Commonspoly.Core.Rules;
using NUnit.Framework;

namespace Commonspoly.Tests
{
    public sealed class CoreBootstrapTests
    {
        [Test]
        public void RandomGenerator_MatchesSourceMulberry32Sequence()
        {
            // Golden values produced by src/utils/prng.ts for seed 123456.
            var expected = new uint[]
            {
                0x61E0940E, 0xCC196C02, 0xFF1C9B0B, 0x28F68699,
                0x3564F924, 0x3B9B3648, 0x799A7BF3, 0x9BA5E066
            };
            var rng = new DeterministicRandom(123456u);
            foreach (var value in expected) Assert.AreEqual(value, rng.NextUInt());
        }

        [Test]
        public void RandomGenerator_RespectsExclusiveUpperBound()
        {
            var rng = new DeterministicRandom(42u);
            for (var i = 0; i < 1000; i++)
                Assert.That(rng.NextInt(1, 7), Is.InRange(1, 6));
        }

        [Test]
        public void BoardCatalog_ContainsAll57OriginalUniqueIds()
        {
            var tiles = BoardTileCatalog.CreateInitialTiles();
            Assert.AreEqual(57, tiles.Count);
            Assert.IsTrue(BoardTileCatalog.ValidateCatalog(tiles));
            Assert.AreEqual(57, tiles.Select(t => t.Id).Distinct().Count());
            Assert.IsTrue(tiles.Any(t => t.Id == 100 && t.Category == TileCategory.AgoraCenter));
        }

        [Test]
        public void DifficultyRolls_ApplySameStateBandsAsSource()
        {
            var rolls = new InitialDifficultyRolls
            {
                Health = 1, Urban = 3, Knowledge = 5, Environment = 6
            };
            var tiles = BoardInitializationRules.CreateDifficultyBoard(rolls);
            Assert.AreEqual(GoodState.Private, tiles.Single(t => t.Id == 2).State);
            Assert.AreEqual(GoodState.Public, tiles.Single(t => t.Id == 5).State);
            Assert.AreEqual(GoodState.Common, tiles.Single(t => t.Id == 6).State);
            Assert.AreEqual(GoodState.Common, tiles.Single(t => t.Id == 7).State);
            Assert.AreEqual(GoodState.Common, tiles.Single(t => t.Id == 4).State);
        }

        [Test]
        public void AgoraColumnEntry_RequiresCollectiveThresholdAtPerimeter()
        {
            Assert.IsNull(BoardInitializationRules.ComputeAgoraColumnMove(5, 1, false));
            var result = BoardInitializationRules.ComputeAgoraColumnMove(5, 4, true);
            Assert.IsNotNull(result);
            Assert.IsTrue(result.EnteredAgora);
            CollectionAssert.AreEqual(new[] { 5, 41, 42, 43, 100 }, result.PathTileIds);
        }

        [Test]
        public void AgoraColumn_UsesReboundAfterMaximumReach()
        {
            var result = BoardInitializationRules.ComputeAgoraColumnMove(43, 2, true);
            Assert.IsNotNull(result);
            Assert.IsTrue(result.ReboundedInColumn);
            Assert.AreEqual(43, result.TargetPosition);
            CollectionAssert.AreEqual(new[] { 43, 100, 43 }, result.PathTileIds);
        }

        [Test]
        public void CharacterCatalog_ContainsEightOfficialCharacters()
        {
            var chars = OfficialCharacterCatalog.CreateCharacters();
            Assert.AreEqual(8, chars.Count);
            Assert.AreEqual(5, chars[0].Wellness);
            Assert.AreEqual(5, chars[0].Legitimacy);
            Assert.AreEqual(6, chars[0].Care);
            Assert.AreEqual("carolina", chars[0].Id);
        }

        [Test]
        public void CardCatalog_ContainsAll44OriginalCardDefinitions()
        {
            Assert.AreEqual(20, CardCatalog.GlobalCards.Count);
            Assert.AreEqual(24, CardCatalog.SituationCards.Count);
            Assert.AreEqual("g_clima", CardCatalog.GlobalCards[0].Id);
            Assert.AreEqual("sit_taller_reparacion", CardCatalog.SituationCards[0].Id);
        }

        [Test]
        public void NewGameSetup_CreatesSoloHumanWithBotCoPlayers()
        {
            var config = new NewGameConfig
            {
                Mode = GameMode.Solo,
                PlayerCount = 4,
                SpeculatorCount = 2,
                Seed = 123456u
            };
            var state = new BasicGameRules().CreateNewGame(config);
            Assert.AreEqual(GamePhase.PlayerTurnReady, state.Phase);
            Assert.AreEqual(57, state.Tiles.Count);
            Assert.AreEqual(4, state.Players.Count);
            Assert.AreEqual(ControllerType.Human, state.Players[0].Controller);
            Assert.AreEqual(3, state.Players.Count(p => p.Controller == ControllerType.Bot));
            Assert.AreEqual(2, state.Speculators.Count);
            Assert.IsTrue(new BasicGameRules().ValidateState(state).Success);
        }

        private static GameState CreateCardTestState()
        {
            var players = OfficialCharacterCatalog.CreateCharacters();
            return new GameState
            {
                Phase = GamePhase.PlayerTurnReady,
                Round = 1,
                Players = players.Take(4).ToList(),
                ActivePlayerIndex = 0,
                Tiles = BoardInitializationRules.CreateDifficultyBoard(new InitialDifficultyRolls())
            };
        }

        [Test]
        public void EveryGlobalCardHasAnExecutableEffect()
        {
            foreach (var card in CardCatalog.GlobalCards)
            {
                var state = CreateCardTestState();
                var result = CardEffectEngine.ApplyGlobal(state, card.Id);
                Assert.IsTrue(result.Applied, "Global effect missing: " + card.Id);
                Assert.IsNotEmpty(result.Message, "Global message missing: " + card.Id);
            }
        }

        [Test]
        public void EverySituationCardHasAnExecutableEffect()
        {
            foreach (var card in CardCatalog.SituationCards)
            {
                var state = CreateCardTestState();
                var result = CardEffectEngine.ApplySituation(state, state.Players[0].Id, card.Id);
                Assert.IsTrue(result.Applied, "Situation effect missing: " + card.Id);
                Assert.IsNotEmpty(result.Message, "Situation message missing: " + card.Id);
            }
        }

        [Test]
        public void GlobalHeatwaveRequiresThreeCommonEnvironmentGoods()
        {
            var state = CreateCardTestState();
            foreach (var tile in state.Tiles) tile.State = GoodState.Private;
            var before = state.Players.Select(p => p.Wellness).ToArray();
            var failed = CardEffectEngine.ApplyGlobal(state, "g_clima");
            Assert.AreEqual("fail", failed.OutcomeKey);
            CollectionAssert.AreEqual(before, state.Players.Select(p => p.Wellness).ToArray());

            foreach (var tile in state.Tiles.Where(t => t.GoodType == GoodType.Environment).Take(3))
                tile.State = GoodState.Common;
            var success = CardEffectEngine.ApplyGlobal(state, "g_clima");
            Assert.AreEqual("success", success.OutcomeKey);
            Assert.AreEqual(before[0] + 1, state.Players[0].Wellness);
        }

        [Test]
        public void SituationRaidAppliesCitizenshipBranch()
        {
            var state = CreateCardTestState();
            var nonCitizen = state.Players.First(p => !p.HasCitizenship);
            var citizen = state.Players.First(p => p.HasCitizenship);
            var nonCitizenBefore = nonCitizen.Wellness;
            var citizenBefore = citizen.Legitimacy;

            var first = CardEffectEngine.ApplySituation(state, nonCitizen.Id, "sit_redada");
            var second = CardEffectEngine.ApplySituation(state, citizen.Id, "sit_redada");

            Assert.AreEqual("noCitizen", first.OutcomeKey);
            Assert.AreEqual(Math.Max(1, nonCitizenBefore - 2), nonCitizen.Wellness);
            Assert.AreEqual("citizen", second.OutcomeKey);
            Assert.AreEqual(citizenBefore + 1, citizen.Legitimacy);
        }

        [Test]
        public void CardDeckUtilityReturnsEachCardExactlyOnce()
        {
            var rng = new DeterministicRandom(123456u);
            var ids = CardDeckUtility.CreateShuffledIds(CardCatalog.GlobalCards, rng);
            Assert.AreEqual(CardCatalog.GlobalCards.Count, ids.Count);
            Assert.AreEqual(ids.Count, ids.Distinct().Count());
            var drawn = CardDeckUtility.Draw(CardCatalog.GlobalCards, ids, 0, rng);
            Assert.AreEqual(ids[0], drawn.Card.Id);
            Assert.AreEqual(1, drawn.NextCursor);
        }

        [Test]
        public void Movement_RollsAroundPerimeterAndMovesToTileActionPhase()
        {
            var state = CreateCardTestState();
            var result = new BasicGameRules().TryRollAndMove(state, 2);
            Assert.IsTrue(result.Success);
            Assert.AreEqual(2, result.Movement.ToPosition);
            Assert.AreEqual(GamePhase.TileActionDecision, result.State.Phase);
            CollectionAssert.AreEqual(new[] { 1, 2 }, result.Movement.PathTileIds);
            Assert.AreEqual(0, state.Players[0].Position, "Source state must not be mutated.");
        }

        [Test]
        public void Movement_AwardsWellnessWhenPassingStart()
        {
            var state = CreateCardTestState();
            state.Players[0].Position = 39;
            var result = new BasicGameRules().TryRollAndMove(state, 2);
            Assert.IsTrue(result.Success);
            Assert.AreEqual(1, result.Movement.ToPosition);
            Assert.IsTrue(result.Movement.PassedStart);
            Assert.AreEqual(1, result.Movement.StartWellnessBonus);
            Assert.AreEqual(6, result.State.Players[0].Wellness);
        }

        [Test]
        public void Movement_AwardsMohaExpandedRulesBonusWhenPassingStart()
        {
            var state = CreateCardTestState();
            state.Players[0].Id = "moha";
            state.Players[0].Position = 39;
            state.Ruleset = RulesetMode.Expanded;
            var result = new BasicGameRules().TryRollAndMove(state, 2);
            Assert.IsTrue(result.Success);
            Assert.AreEqual(2, result.Movement.StartWellnessBonus);
            Assert.AreEqual(7, result.State.Players[0].Wellness);
        }

        [Test]
        public void Movement_ReboundsTwoSpacesBeforeBlockedPerimeterTile()
        {
            var state = CreateCardTestState();
            state.Speculators.Add(new SpeculatorState { Id = 90, Position = 5, Name = "S1" });
            state.Players[1].Position = 5;
            var result = new BasicGameRules().TryRollAndMove(state, 5);
            Assert.IsTrue(result.Success);
            Assert.IsTrue(result.Movement.Rebounded);
            Assert.AreEqual(3, result.Movement.ToPosition);
            Assert.AreEqual(3, result.State.Players[0].Position);
        }

        [Test]
        public void Movement_EntersAgoraOnlyWhenCollectiveLegitimacyIsReached()
        {
            var state = CreateCardTestState();
            state.Players.ForEach(p => p.Legitimacy = 10);
            state.Players[0].Position = 5;
            var result = new BasicGameRules().TryRollAndMove(state, 4);
            Assert.IsTrue(result.Success);
            Assert.IsTrue(result.Movement.EnteredAgora);
            Assert.AreEqual(100, result.Movement.ToPosition);
            Assert.IsTrue(result.State.Players[0].InAgora);
            Assert.AreEqual(GamePhase.AgoraCouncil, result.State.Phase);
            CollectionAssert.AreEqual(new[] { 41, 42, 43, 100 }, result.Movement.PathTileIds);
        }

        [Test]
        public void Movement_PlayerInAgoraExitsUsingDiceModuloFour()
        {
            var state = CreateCardTestState();
            state.Players[0].Position = 100;
            state.Players[0].InAgora = true;
            state.Players[0].RoundsInAgora = 1;
            var result = new BasicGameRules().TryRollAndMove(state, 1);
            Assert.IsTrue(result.Success);
            Assert.IsTrue(result.Movement.ExitedAgora);
            Assert.AreEqual(15, result.Movement.ToPosition);
            Assert.IsFalse(result.State.Players[0].InAgora);
            CollectionAssert.AreEqual(new[] { 100, 15 }, result.Movement.PathTileIds);
        }

        [Test]
        public void NewGameSetup_InitializesDeterministicCardQueues()
        {
            var rules = new BasicGameRules();
            var config = new NewGameConfig { Seed = 7788u, PlayerCount = 4 };
            var first = rules.CreateNewGame(config);
            var second = rules.CreateNewGame(config);
            CollectionAssert.AreEqual(first.GlobalDeckIds, second.GlobalDeckIds);
            CollectionAssert.AreEqual(first.SituationDeckIds, second.SituationDeckIds);
            Assert.AreEqual(20, first.GlobalDeckIds.Count);
            Assert.AreEqual(24, first.SituationDeckIds.Count);
        }

        [Test]
        public void CardRuntime_DrawAndAcknowledgeGlobalCardUpdatesDeckAndAppliesEffect()
        {
            var state = new BasicGameRules().CreateNewGame(new NewGameConfig { Seed = 9876u, PlayerCount = 4 });
            var drawn = CardRuntimeRules.DrawGlobalCard(state);
            Assert.IsTrue(drawn.Success);
            Assert.AreEqual(GamePhase.GlobalCard, drawn.State.Phase);
            Assert.AreEqual(1, drawn.State.GlobalDeckCursor);
            Assert.IsNotNull(drawn.State.CurrentGlobalCardId);

            var applied = CardRuntimeRules.AcknowledgeGlobalCard(drawn.State);
            Assert.IsTrue(applied.Success);
            Assert.IsTrue(applied.Effect.Applied);
            Assert.AreEqual(GamePhase.PlayerTurnReady, applied.State.Phase);
            Assert.IsNull(applied.State.CurrentGlobalCardId);
        }

        [Test]
        public void CardRuntime_DrawAndApplySituationCardTargetsActivePlayer()
        {
            var state = new BasicGameRules().CreateNewGame(new NewGameConfig { Seed = 9876u, PlayerCount = 4 });
            var activeId = state.ActivePlayer.Id;
            var beforeW = state.ActivePlayer.Wellness;
            var draw = CardRuntimeRules.DrawSituationCard(state);
            Assert.IsTrue(draw.Success);
            Assert.AreEqual(1, draw.State.SituationDeckCursor);
            Assert.IsNotNull(draw.State.CurrentSituationCardId);

            var apply = CardRuntimeRules.ApplyCurrentSituationCard(draw.State);
            Assert.IsTrue(apply.Success);
            Assert.IsTrue(apply.Effect.Applied);
            Assert.AreEqual(activeId, apply.State.ActivePlayer.Id);
            Assert.IsNull(apply.State.CurrentSituationCardId);
            Assert.AreNotEqual(GamePhase.GameOver, apply.State.Phase);
            Assert.AreEqual(0, state.ActivePlayer.Wellness - beforeW, "Original state should remain unchanged.");
        }

        [Test]
        public void ResourceUnlock_TransitionsPrivateToPublicThenCommon()
        {
            var state = CreateCardTestState();
            state.Phase = GamePhase.TileActionDecision;
            state.Players[0].Position = 2;
            state.Players[0].Wellness = 10;
            state.Tiles.Single(t => t.Id == 2).State = GoodState.Private;

            var first = ResourceActionRules.UnlockCurrentTile(state);
            Assert.IsTrue(first.Success);
            Assert.AreEqual(GoodState.Public, first.NewTileState);
            Assert.AreEqual(6, first.State.Players[0].Wellness);
            Assert.AreEqual(2, first.State.Players[0].NeighborhoodReputation);

            var second = ResourceActionRules.UnlockCurrentTile(first.State);
            Assert.IsTrue(second.Success);
            Assert.AreEqual(GoodState.Common, second.NewTileState);
            Assert.AreEqual(2, second.State.Players[0].Wellness);
            Assert.AreEqual(5, second.State.Players[0].NeighborhoodReputation);
        }

        [Test]
        public void ResourcePassOnPublicTileRewardsAndPenalizesSelfishRent()
        {
            var state = CreateCardTestState();
            state.Phase = GamePhase.TileActionDecision;
            state.Players[0].Position = 2;
            state.Players[0].Wellness = 10;
            state.Tiles.Single(t => t.Id == 2).State = GoodState.Public;

            var result = ResourceActionRules.PassCurrentTile(state);
            Assert.IsTrue(result.Success);
            Assert.AreEqual(1, result.WellnessReward);
            Assert.AreEqual(1, result.LegitimacyReward);
            Assert.AreEqual(-2, result.ReputationDelta);
            Assert.AreEqual(11, result.State.Players[0].Wellness);
            Assert.AreEqual(6, result.State.Players[0].Legitimacy);
            Assert.AreEqual(-2, result.State.Players[0].NeighborhoodReputation);
        }

        [Test]
        public void ResourceUnlock_AppliesMatsukoUniqueBonusWhenCommoning()
        {
            var state = CreateCardTestState();
            state.Phase = GamePhase.TileActionDecision;
            state.ActivePlayerIndex = 2;
            state.Players[2].Position = 6;
            state.Players[2].Wellness = 10;
            state.Tiles.Single(t => t.Id == 6).State = GoodState.Public;

            var result = ResourceActionRules.UnlockCurrentTile(state);
            Assert.IsTrue(result.Success);
            Assert.AreEqual(GoodState.Common, result.NewTileState);
            Assert.AreEqual(6, result.State.Players[2].Legitimacy);
        }

        [Test]
        public void ReputationRules_UseCorrectCostBandsAndClampRange()
        {
            var player = new PlayerState { Id = "test", NeighborhoodReputation = 10 };
            Assert.AreEqual(-2, ReputationRules.GetProfile(player).TransactionCostDelta);
            ReputationRules.ApplyDelta(player, 50, "test action", 2);
            Assert.AreEqual(20, player.NeighborhoodReputation);
            Assert.AreEqual(1, player.ReputationHistory.Count);
            player.NeighborhoodReputation = -10;
            Assert.AreEqual(2, ReputationRules.GetProfile(player).TransactionCostDelta);
        }

        [Test]
        public void TileLanding_InalienableCommonGrantsTwoWellnessAndLegitimacy()
        {
            var state = CreateCardTestState();
            state.Phase = GamePhase.TileActionDecision;
            state.Players[0].Position = 4;
            var result = TileLandingRules.Resolve(state);
            Assert.IsTrue(result.Success);
            Assert.AreEqual(LandingResolutionKind.TurnCanAdvance, result.Kind);
            Assert.AreEqual(7, result.State.Players[0].Wellness);
            Assert.AreEqual(7, result.State.Players[0].Legitimacy);
        }

        [Test]
        public void TileLanding_BankAndDetentionApplyTheirOriginalPenalties()
        {
            var state = CreateCardTestState();
            state.Phase = GamePhase.TileActionDecision;
            state.Players[0].Position = 28;
            var bank = TileLandingRules.Resolve(state);
            Assert.AreEqual(1, bank.State.Players[0].Wellness);
            Assert.AreEqual(-2, bank.State.Players[0].NeighborhoodReputation);

            state.Players[0].Position = 18;
            var detention = TileLandingRules.Resolve(state);
            Assert.IsTrue(detention.State.Players[0].IsDetained);
            Assert.AreEqual(1, detention.State.Players[0].DetentionRoundsLeft);
        }

        [Test]
        public void TileLanding_SituationTileDrawsPendingCard()
        {
            var state = new BasicGameRules().CreateNewGame(new NewGameConfig { Seed = 13579u, PlayerCount = 4 });
            state.Phase = GamePhase.TileActionDecision;
            state.ActivePlayer.Position = 3;
            var result = TileLandingRules.Resolve(state);
            Assert.IsTrue(result.Success);
            Assert.AreEqual(LandingResolutionKind.NeedsSituationCard, result.Kind);
            Assert.IsNotNull(result.State.CurrentSituationCardId);
            Assert.AreEqual(1, result.State.SituationDeckCursor);
        }

        [Test]
        public void TileLanding_TragedyOffersOnlyCommonNonInalienableGoods()
        {
            var state = CreateCardTestState();
            state.Phase = GamePhase.TileActionDecision;
            state.ActivePlayer.Position = 20;
            foreach (var tile in state.Tiles) tile.State = GoodState.Private;
            state.Tiles.Single(t => t.Id == 1).State = GoodState.Common;
            state.Tiles.Single(t => t.Id == 4).State = GoodState.Common;
            var result = TileLandingRules.Resolve(state);
            Assert.AreEqual(LandingResolutionKind.NeedsTragedyDecision, result.Kind);
            CollectionAssert.Contains(result.TragedyCandidateTileIds, 1);
            CollectionAssert.DoesNotContain(result.TragedyCandidateTileIds, 4);
        }

        [Test]
        public void GameEndRules_RecognizeTotalCommonVictory()
        {
            var state = CreateCardTestState();
            foreach (var tile in state.Tiles)
                if (tile.Category == TileCategory.Resource || tile.Category == TileCategory.AgoraEntry)
                    tile.State = GoodState.Common;
            var result = GameEndRules.Evaluate(state, 12);
            Assert.IsTrue(result.IsGameOver);
            Assert.AreEqual(GameResult.Victory, result.Result);
            Assert.AreEqual(GamePhase.GameOver, result.State.Phase);
        }

        [Test]
        public void GameEndRules_RecognizeRoundTwentyDrawAndDefeat()
        {
            var state = CreateCardTestState();
            foreach (var tile in state.Tiles)
                if (tile.Category == TileCategory.Resource || tile.Category == TileCategory.AgoraEntry)
                    tile.State = GoodState.Public;
            var draw = GameEndRules.Evaluate(state, 21);
            Assert.AreEqual(GameResult.Draw, draw.Result);

            state.Tiles.First(t => t.Category == TileCategory.Resource).State = GoodState.Private;
            var defeat = GameEndRules.Evaluate(state, 21);
            Assert.AreEqual(GameResult.Defeat, defeat.Result);
        }

        [Test]
        public void SeededRolls_AreRepeatableFromSameGameSnapshot()
        {
            var config = new NewGameConfig { Seed = 24680u, PlayerCount = 4, SpeculatorCount = 0 };
            var rules = new BasicGameRules();
            var first = rules.CreateNewGame(config);
            var second = rules.CreateNewGame(config);
            var a = rules.TryRollAndMove(first);
            var b = rules.TryRollAndMove(second);
            Assert.IsTrue(a.Success);
            Assert.IsTrue(b.Success);
            Assert.AreEqual(a.Movement.DiceValue, b.Movement.DiceValue);
            Assert.AreEqual(a.Movement.ToPosition, b.Movement.ToPosition);
            Assert.AreEqual(a.State.RandomState, b.State.RandomState);
        }

        [Test]
        public void SpeculatorTurn_IsDeterministicForSameSeededSnapshot()
        {
            var state = new BasicGameRules().CreateNewGame(new NewGameConfig
            {
                Seed = 4321u, PlayerCount = 4, SpeculatorCount = 2, Difficulty = DifficultyLevel.InTransition
            });
            state.Phase = GamePhase.TileActionDecision;
            state.ActivePlayerIndex = state.Players.Count - 1;
            var first = SpeculatorTurnRules.Execute(state);
            var second = SpeculatorTurnRules.Execute(state);
            Assert.IsTrue(first.Success);
            Assert.IsTrue(second.Success);
            CollectionAssert.AreEqual(
                first.State.Speculators.Select(s => s.Position).ToArray(),
                second.State.Speculators.Select(s => s.Position).ToArray());
            CollectionAssert.AreEqual(
                first.Actions.Select(a => a.Kind).ToArray(),
                second.Actions.Select(a => a.Kind).ToArray());
            Assert.AreEqual(first.State.RandomState, second.State.RandomState);
        }

        [Test]
        public void DetentionRescue_CostsBailAndRestoresVictim()
        {
            var state = new BasicGameRules().CreateNewGame(new NewGameConfig { PlayerCount = 4, SpeculatorCount = 1 });
            state.Phase = GamePhase.SpeculatorTurn;
            state.PendingDetentionRescue = true;
            state.Players[0].Wellness = 10;
            state.Players[1].IsDetained = true;
            state.Players[1].DetentionRoundsLeft = 2;
            var result = TurnCycleRules.ResolveDetentionRescue(state, state.Players[0].Id, state.Players[1].Id);
            Assert.IsTrue(result.Success);
            Assert.AreEqual(7, result.State.Players[0].Wellness, "Carolina's care network refunds one point after the four-point bail.");
            Assert.AreEqual(4, result.State.Players[0].NeighborhoodReputation);
            Assert.IsFalse(result.State.Players[1].IsDetained);
            Assert.AreEqual(GamePhase.RoundTransition, result.State.Phase);
        }

        [Test]
        public void TurnCycle_AdvancesPlayersThenSpeculatorsThenNextRoundGlobalCard()
        {
            var state = new BasicGameRules().CreateNewGame(new NewGameConfig
            {
                Seed = 8899u, PlayerCount = 2, SpeculatorCount = 0
            });
            state.Phase = GamePhase.TileActionDecision;
            var nextPlayer = TurnCycleRules.AdvancePlayer(state);
            Assert.IsTrue(nextPlayer.Success);
            Assert.AreEqual(1, nextPlayer.State.ActivePlayerIndex);
            Assert.AreEqual(GamePhase.PlayerTurnReady, nextPlayer.State.Phase);

            nextPlayer.State.Phase = GamePhase.TileActionDecision;
            var specPhase = TurnCycleRules.AdvancePlayer(nextPlayer.State);
            Assert.IsTrue(specPhase.Success);
            Assert.AreEqual(GamePhase.RoundTransition, specPhase.State.Phase);

            var nextRound = TurnCycleRules.FinishSpeculatorTurnAndStartNextRound(specPhase.State);
            Assert.IsTrue(nextRound.Success);
            Assert.AreEqual(2, nextRound.State.Round);
            Assert.AreEqual(GamePhase.GlobalCard, nextRound.State.Phase);
            Assert.IsNotNull(nextRound.State.CurrentGlobalCardId);
        }

        [Test]
        public void TurnCycle_StopsAtRoundTwentyOutcomeBeforeDrawingNextCard()
        {
            var state = new BasicGameRules().CreateNewGame(new NewGameConfig { PlayerCount = 2, SpeculatorCount = 0 });
            state.Round = 20;
            state.Phase = GamePhase.RoundTransition;
            foreach (var tile in state.Tiles)
                if (tile.Category == TileCategory.Resource || tile.Category == TileCategory.AgoraEntry)
                    tile.State = GoodState.Public;

            var result = TurnCycleRules.FinishSpeculatorTurnAndStartNextRound(state);
            Assert.IsTrue(result.Success);
            Assert.AreEqual(GamePhase.GameOver, result.State.Phase);
            Assert.AreEqual(GameResult.Draw, result.State.Result);
        }

        [Test]
        public void AgoraArrival_WaitsForThreeParticipantsBeforeCallingAssembly()
        {
            var state = CreateCardTestState();
            state.Phase = GamePhase.AgoraCouncil;
            state.Players.ForEach(p => p.Legitimacy = 10);
            state.ActivePlayer.Position = 100;
            state.ActivePlayer.InAgora = true;
            state.ActivePlayer.RoundsInAgora = 1;

            var result = AgoraRules.ResolveArrival(state);
            Assert.IsTrue(result.Success);
            Assert.IsFalse(result.State.PendingAgoraVote);
            Assert.AreEqual(1, result.State.ActivePlayerIndex);
            Assert.IsTrue(result.State.Players[0].InAgora);
            Assert.AreEqual(GamePhase.PlayerTurnReady, result.State.Phase);
        }

        [Test]
        public void AgoraArrival_ThreeCharactersTriggerWholeAssemblyAndVote()
        {
            var state = CreateCardTestState();
            state.Phase = GamePhase.AgoraCouncil;
            state.Players.ForEach(p => p.Legitimacy = 10);
            state.Players[1].Position = 100;
            state.Players[1].InAgora = true;
            state.Players[2].Position = 100;
            state.Players[2].InAgora = true;
            state.ActivePlayer.Position = 100;
            state.ActivePlayer.InAgora = true;

            var result = AgoraRules.ResolveArrival(state);
            Assert.IsTrue(result.Success);
            Assert.IsTrue(result.State.PendingAgoraVote);
            Assert.AreEqual(GamePhase.AgoraCouncil, result.State.Phase);
            Assert.IsTrue(result.State.Players.All(p => p.InAgora && p.Position == 100));
        }

        [Test]
        public void AgoraInsurrection_ConvertsWholeCategoryAndReturnsPlayersToExitCorners()
        {
            var state = CreateCardTestState();
            state.Phase = GamePhase.AgoraCouncil;
            state.PendingAgoraVote = true;
            state.Players.ForEach(p =>
            {
                p.Position = 100;
                p.InAgora = true;
                p.Legitimacy = 10;
            });
            var result = AgoraRules.ExecuteInsurrection(state, GoodType.Health);
            Assert.IsTrue(result.Success);
            Assert.IsFalse(result.State.PendingAgoraVote);
            Assert.AreEqual(0, result.State.Players[0].Position);
            Assert.AreEqual(10, result.State.Players[1].Position);
            Assert.AreEqual(20, result.State.Players[2].Position);
            Assert.AreEqual(30, result.State.Players[3].Position);
            Assert.IsTrue(result.State.Tiles
                .Where(t => t.GoodType == GoodType.Health)
                .All(t => t.State == GoodState.Common));
            Assert.IsTrue(result.State.Players.All(p => p.NeighborhoodReputation == 3));
        }

        [Test]
        public void AgoraBotCategoryChoicePrefersLargestRemainingSectorAndTiesFavorHealth()
        {
            var state = CreateCardTestState();
            foreach (var tile in state.Tiles.Where(t => t.GoodType == GoodType.Health))
                tile.State = GoodState.Common;
            foreach (var tile in state.Tiles.Where(t => t.GoodType == GoodType.Urban))
                tile.State = GoodState.Private;
            Assert.AreEqual(GoodType.Urban, AgoraRules.ChooseBestCategory(state));

            foreach (var tile in state.Tiles.Where(t => t.GoodType == GoodType.Health))
                tile.State = GoodState.Private;
            foreach (var tile in state.Tiles.Where(t => t.GoodType == GoodType.Urban))
                tile.State = GoodState.Private;
            Assert.AreEqual(GoodType.Health, AgoraRules.ChooseBestCategory(state));
        }

        [Test]
        public void BotWaitsInAgoraWithOneWellnessAndOneReputationGain()
        {
            var state = new BasicGameRules().CreateNewGame(new NewGameConfig
            {
                PlayerCount = 4, SpeculatorCount = 0, Mode = GameMode.Solo
            });
            state.ActivePlayer.Controller = ControllerType.Bot;
            state.ActivePlayer.Position = 100;
            state.ActivePlayer.InAgora = true;
            state.ActivePlayer.RoundsInAgora = 1;
            state.ActivePlayer.Wellness = 5;

            Assert.IsTrue(BotDecisionRules.ShouldWaitInAgora(state.ActivePlayer));
            var next = BotDecisionRules.WaitInAgora(state);
            Assert.AreEqual(4, next.Players[0].Wellness);
            Assert.AreEqual(2, next.Players[0].RoundsInAgora);
            Assert.AreEqual(1, next.Players[0].NeighborhoodReputation);
            Assert.AreEqual(5, state.Players[0].Wellness, "The original state must remain unchanged.");
        }

        [Test]
        public void BotAgoraShortcut_OnlyAllowsOffColumnEntryInExpandedRules()
        {
            var state = new BasicGameRules().CreateNewGame(new NewGameConfig
            {
                PlayerCount = 4, SpeculatorCount = 0, Mode = GameMode.Solo
            });
            state.ActivePlayer.Controller = ControllerType.Bot;
            state.ActivePlayer.Position = 6;
            state.Players.ForEach(p => p.Legitimacy = 10);
            state.Round = 4;

            var official = AgoraRules.TryBotShortcut(state);
            Assert.IsFalse(official.Success);
            Assert.AreEqual("BOT_SHORTCUT_NOT_AVAILABLE", official.ErrorCode);

            state.Ruleset = RulesetMode.Expanded;
            var expanded = AgoraRules.TryBotShortcut(state);
            Assert.IsTrue(expanded.Success);
            Assert.IsTrue(expanded.State.Players[0].InAgora);
            Assert.AreEqual(1, expanded.State.ActivePlayerIndex,
                "With fewer than three people in the Agora, the bot's turn ends.");
        }

        [Test]
        public void BotInTurnCanRescueDetainedTeammateAndContinueItsTurn()
        {
            var state = new BasicGameRules().CreateNewGame(new NewGameConfig
            {
                PlayerCount = 4, SpeculatorCount = 0, Mode = GameMode.Solo
            });
            state.Players[0].Controller = ControllerType.Bot;
            state.Players[0].Wellness = 5;
            state.Players[1].IsDetained = true;
            state.Players[1].DetentionRoundsLeft = 2;

            var result = TurnCycleRules.ResolveInTurnRescue(state, state.Players[0].Id, state.Players[1].Id);
            Assert.IsTrue(result.Success);
            Assert.AreEqual(GamePhase.PlayerTurnReady, result.State.Phase);
            Assert.AreEqual(2, result.State.Players[0].Wellness);
            Assert.IsFalse(result.State.Players[1].IsDetained);
            Assert.AreEqual(4, result.State.Players[0].NeighborhoodReputation);
        }

        [Test]
        public void BotResourceDecisionUsesStrictWellnessReserve()
        {
            var state = CreateCardTestState();
            state.ActivePlayer.Controller = ControllerType.Bot;
            state.ActivePlayer.Position = 2;
            state.ActivePlayer.Wellness = 4;
            state.Tiles.Single(t => t.Id == 2).State = GoodState.Private;
            Assert.IsFalse(BotDecisionRules.ShouldUnlockCurrentResource(state));

            state.ActivePlayer.Wellness = 5;
            Assert.IsTrue(BotDecisionRules.ShouldUnlockCurrentResource(state));
        }

        [Test]
        public void CrisisRules_DecrementActiveCrisisAndExpireAtZero()
        {
            var active = new UnexpectedCrisisEvent
            {
                Id = "crisis_urban_bubble",
                Title = "Burbuja",
                AffectsAllGoods = false,
                AffectedGoodType = GoodType.Urban,
                TurnsRemaining = 2,
                TotalTurns = 5
            };
            var random = new DeterministicRandom(1u);
            var continuing = CrisisRules.EvaluateTurn(active, 0, 3, active.Id, random);
            Assert.IsNotNull(continuing.Next);
            Assert.AreEqual(1, continuing.Next.TurnsRemaining);
            Assert.IsNull(continuing.Expired);

            var expiring = CrisisRules.EvaluateTurn(continuing.Next, 0, 3, active.Id, random);
            Assert.IsNull(expiring.Next);
            Assert.IsNotNull(expiring.Expired);
            Assert.AreEqual(0, expiring.TurnsSinceLast);
        }

        [Test]
        public void CrisisRules_RespectCooldownAndCanGenerateNonRepeatingCrisis()
        {
            var tooEarly = CrisisRules.EvaluateTurn(null, 1, 2, null, new DeterministicRandom(123u));
            Assert.IsNull(tooEarly.Triggered);
            Assert.AreEqual(2, tooEarly.TurnsSinceLast);

            var triggered = false;
            for (uint seed = 1; seed < 300 && !triggered; seed++)
            {
                var result = CrisisRules.EvaluateTurn(
                    null, 2, 2, "crisis_urban_bubble", new DeterministicRandom(seed));
                if (result.Triggered == null) continue;
                triggered = true;
                Assert.AreNotEqual("crisis_urban_bubble", result.Triggered.Id);
                Assert.AreEqual(result.Triggered.TotalTurns, result.Triggered.TurnsRemaining);
            }
            Assert.IsTrue(triggered, "A crisis should be reachable with the source probability over many deterministic seeds.");
        }

        [Test]
        public void DynamicWeatherRules_ExpireCurrentEventAndGenerateAffectedTiles()
        {
            var active = new DynamicWeatherEvent
            {
                Id = "weather_drought_1",
                Kind = DynamicWeatherEventKind.Drought,
                TurnsRemaining = 1,
                TotalTurns = 4
            };
            var expired = DynamicWeatherRules.EvaluateTurn(
                active, 0, BoardTileCatalog.CreateInitialTiles(), 2, active.Kind,
                new WeatherAdvancedConfig(), new DeterministicRandom(1u));
            Assert.IsNull(expired.Next);
            Assert.IsNotNull(expired.Expired);

            var found = false;
            for (uint seed = 1; seed < 100 && !found; seed++)
            {
                var generated = DynamicWeatherRules.EvaluateTurn(
                    null, 1, BoardTileCatalog.CreateInitialTiles(), 4, null,
                    new WeatherAdvancedConfig { EventFrequencyMultiplier = 2.0, MinCooldownTurns = 1 },
                    new DeterministicRandom(seed));
                if (generated.Triggered == null) continue;
                found = true;
                Assert.That(generated.Triggered.AffectedTileIds.Count, Is.InRange(3, 5));
                Assert.AreEqual(generated.Triggered.AffectedTileIds.Count,
                    generated.Triggered.AffectedTileIds.Distinct().Count());
                Assert.IsTrue(generated.Triggered.AffectedTileIds.All(id =>
                    BoardTileCatalog.CreateInitialTiles().Any(t => t.Id == id)));
            }
            Assert.IsTrue(found, "A weather event should be reachable over many deterministic seeds.");
        }

        [Test]
        public void ExpandedResourceActions_ApplyActiveCrisisAndWeatherModifiers()
        {
            var state = new BasicGameRules().CreateNewGame(new NewGameConfig
            {
                PlayerCount = 4, SpeculatorCount = 0, Ruleset = RulesetMode.Expanded
            });
            state.ActivePlayer.Position = 2;
            state.ActivePlayer.Wellness = 20;
            state.Tiles.Single(t => t.Id == 2).State = GoodState.Private;
            state.ActiveCrisis = new UnexpectedCrisisEvent
            {
                Id = "crisis_market_inflation",
                AffectsAllGoods = true,
                UnlockCostDelta = 2,
                CommonYieldDelta = -1,
                TurnsRemaining = 3
            };
            state.ActiveWeatherEvent = new DynamicWeatherEvent
            {
                Id = "weather_test",
                AffectedTileIds = new System.Collections.Generic.List<int> { 2 },
                UnlockCostDelta = 2,
                ResourceYieldDelta = -1,
                TurnsRemaining = 2
            };

            var cost = ResourceActionRules.GetEffectiveUnlockCost(state.Tiles.Single(t => t.Id == 2), state.ActivePlayer, state);
            Assert.AreEqual(7, cost.EffectiveCost,
                "Carolina base 4, unique health discount -1, +2 crisis and +2 weather.");

            state.Tiles.Single(t => t.Id == 2).State = GoodState.Common;
            var reward = ResourceActionRules.GetEffectiveResourceReward(
                state.Tiles.Single(t => t.Id == 2), state.ActivePlayer, 2, 2, state);
            Assert.AreEqual(1, reward.Wellness);
            Assert.AreEqual(2, reward.Legitimacy);
        }

        [Test]
        public void ExpandedTurnCycle_AdvancesEventsButOfficialModeDoesNotTriggerThem()
        {
            var expanded = new BasicGameRules().CreateNewGame(new NewGameConfig
            {
                PlayerCount = 2, SpeculatorCount = 0, Ruleset = RulesetMode.Expanded
            });
            expanded.ActivePlayerIndex = 0;
            expanded.TurnsSinceLastCrisis = 0;
            expanded.TurnsSinceLastWeatherEvent = 0;
            var advanced = TurnCycleRules.AdvancePlayer(expanded);
            Assert.IsTrue(advanced.Success);
            Assert.AreEqual(1, advanced.State.TurnsSinceLastCrisis);
            Assert.AreEqual(1, advanced.State.TurnsSinceLastWeatherEvent);

            var official = new BasicGameRules().CreateNewGame(new NewGameConfig
            {
                PlayerCount = 2, SpeculatorCount = 0, Ruleset = RulesetMode.Official
            });
            var standard = TurnCycleRules.AdvancePlayer(official);
            Assert.IsTrue(standard.Success);
            Assert.AreEqual(0, standard.State.TurnsSinceLastCrisis);
            Assert.IsNull(standard.State.ActiveCrisis);
            Assert.AreEqual(0, standard.State.TurnsSinceLastWeatherEvent);
        }

        [Test]
        public void NeighborhoodReferendum_RequiresAnEligiblePollingStation()
        {
            var state = CreateCardTestState();
            state.NeighborhoodDecision = NeighborhoodDecisionRules.Create(state).NeighborhoodDecision;
            state.ActivePlayer.Position = 2;
            var result = NeighborhoodDecisionRules.CastCurrentPlayerVote(state);
            Assert.IsFalse(result.Success);
            Assert.AreEqual("NOT_AT_POLLING_STATION", result.ErrorCode);
        }

        [Test]
        public void NeighborhoodReferendum_UsesReputationWeightAndConvertsFirstEligibleGoodAtQuorum()
        {
            var state = CreateCardTestState();
            state.NeighborhoodDecision = NeighborhoodDecisionRules.Create(state).NeighborhoodDecision;
            state.ActivePlayer.Position = 4;
            state.ActivePlayer.Wellness = 5;
            var first = NeighborhoodDecisionRules.CastCurrentPlayerVote(state);
            Assert.IsTrue(first.Success);
            Assert.IsFalse(first.QuorumReached);
            Assert.AreEqual(1.0, first.VoteWeight);
            Assert.AreEqual(1.0, first.TrustAccumulated);
            Assert.AreEqual(7, first.State.Players[0].Wellness);
            Assert.AreEqual(7, first.State.Players[0].Legitimacy);
            Assert.AreEqual(2, first.State.Players[0].NeighborhoodReputation);

            first.State.ActivePlayerIndex = 1;
            first.State.ActivePlayer.Position = 14;
            first.State.ActivePlayer.NeighborhoodReputation = 10;
            var second = NeighborhoodDecisionRules.CastCurrentPlayerVote(first.State);
            Assert.IsTrue(second.Success);
            Assert.IsTrue(second.QuorumReached);
            Assert.AreEqual(2.0, second.VoteWeight);
            Assert.IsNull(second.State.NeighborhoodDecision);
            Assert.AreEqual(GoodState.Common, second.State.Tiles.Single(t => t.Id == 1).State);
            Assert.AreEqual("neighborhood_referendum", second.State.Tiles.Single(t => t.Id == 1).TransformedById);
            Assert.AreEqual(8, second.State.Players[1].Legitimacy);
            Assert.AreEqual(12, second.State.Players[1].NeighborhoodReputation);
        }

        [Test]
        public void NeighborhoodReferendum_PreventsDuplicateVotes()
        {
            var state = CreateCardTestState();
            state.NeighborhoodDecision = NeighborhoodDecisionRules.Create(state).NeighborhoodDecision;
            state.ActivePlayer.Position = 4;
            var first = NeighborhoodDecisionRules.CastCurrentPlayerVote(state);
            Assert.IsTrue(first.Success);
            var second = NeighborhoodDecisionRules.CastCurrentPlayerVote(first.State);
            Assert.IsFalse(second.Success);
            Assert.AreEqual("ALREADY_VOTED", second.ErrorCode);
        }

        [Test]
        public void WeatherRules_ResolvesManualModeAndFavorableSituationBonuses()
        {
            var state = new BasicGameRules().CreateNewGame(new NewGameConfig
            {
                PlayerCount = 4, SpeculatorCount = 0, Ruleset = RulesetMode.Expanded, Seed = 987u
            });
            state.WeatherMode = WeatherMode.Sunny;
            var weather = WeatherRules.ResolveWeather(state);
            Assert.AreEqual(WeatherType.Sunny, weather.Type);
            Assert.IsTrue(weather.IsFavorableForSituationCards);

            state.CurrentSituationCardId = "sit_taller_reparacion";
            var beforeWellness = state.ActivePlayer.Wellness;
            var beforeLegitimacy = state.ActivePlayer.Legitimacy;
            var result = CardRuntimeRules.ApplyCurrentSituationCard(state);
            Assert.IsTrue(result.Success);
            Assert.AreEqual(beforeWellness + 3, result.State.ActivePlayer.Wellness);
            Assert.AreEqual(beforeLegitimacy + 2, result.State.ActivePlayer.Legitimacy);
            StringAssert.Contains("Clima óptimo", result.Effect.Message);
        }

        [Test]
        public void WeatherRules_AutomaticCycleUsesEnvironmentalBalanceAndActiveEvent()
        {
            var state = new BasicGameRules().CreateNewGame(new NewGameConfig
            {
                PlayerCount = 2, SpeculatorCount = 0, Ruleset = RulesetMode.Expanded
            });
            state.WeatherMode = WeatherMode.Auto;
            foreach (var tile in state.Tiles.Where(t => t.GoodType == GoodType.Environment))
                tile.State = GoodState.Common;
            var ecological = WeatherRules.ResolveWeather(state);
            Assert.IsTrue(ecological.Type == WeatherType.Rain || ecological.Type == WeatherType.Sunny);

            state.ActiveWeatherEvent = new DynamicWeatherEvent
            {
                Kind = DynamicWeatherEventKind.TorrentialRain,
                WeatherType = WeatherType.Rain,
                Title = "Lluvia de prueba",
                Description = "Evento climático activo",
                TurnsRemaining = 2
            };
            var eventWeather = WeatherRules.ResolveWeather(state);
            Assert.AreEqual(WeatherType.Rain, eventWeather.Type);
            Assert.AreEqual("Lluvia de prueba", eventWeather.Label);
            Assert.That(eventWeather.Intensity, Is.GreaterThanOrEqualTo(0.84));
        }

        [Test]
        public void StateValidator_RejectsRoundAboveTwenty()
        {
            var state = new GameState { Round = 21 };
            state.Players.Add(new PlayerState { Id = "p1" });
            state.Players.Add(new PlayerState { Id = "p2" });
            var result = new BasicGameRules().ValidateState(state);
            Assert.IsFalse(result.Success);
            Assert.AreEqual("ROUND_OUT_OF_RANGE", result.ErrorCode);
        }
    }
}
