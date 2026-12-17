using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using Commonspoly.Core.Domain;
using Commonspoly.Core.Randomness;
using Commonspoly.Core.Rules;
using Commonspoly.Presentation;
using NUnit.Framework;

namespace Commonspoly.Tests
{
    public sealed class CommonspolyLocalSaveStoreTests
    {
        private static GameState CreateState()
        {
            return new BasicGameRules().CreateNewGame(new NewGameConfig
            {
                Seed = 918273u,
                Mode = GameMode.Solo,
                PlayerCount = 2,
                HumanPlayerCount = 1,
                SpeculatorCount = 1,
                Difficulty = DifficultyLevel.InTransition,
                Ruleset = RulesetMode.Expanded
            });
        }

        private static GameState CreateRescuePendingState()
        {
            var state = CreateState();
            state.Phase = GamePhase.SpeculatorTurn;
            state.PendingDetentionRescue = true;
            state.ActivePlayerIndex = 1;
            state.Players[0].IsDetained = true;
            state.Players[0].DetentionRoundsLeft = 2;
            return state;
        }

        [Test]
        public void JsonRoundTrip_PreservesPendingChoicesDecksAndDeterministicContinuation()
        {
            var source = CreateState();
            source.Phase = GamePhase.TileActionDecision;
            source.CurrentDiceRoll = 5;
            source.CurrentSituationCardId = source.SituationDeckIds[0];
            source.GlobalDeckCursor = 2;
            source.SituationDeckCursor = 3;
            source.PendingAgoraVote = true;
            source.PendingDetentionRescue = false;
            source.LastWeatherKind = DynamicWeatherEventKind.SolarBloom;
            source.TurnsSinceLastWeatherEvent = 4;
            source.LastCrisisId = "crisis_water_stress";
            source.TurnsSinceLastCrisis = 2;

            PlayerState player = source.Players[0];
            player.Bio = "Defensora del conocimiento libre";
            player.UniqueBonusId = "bonus_open_knowledge";
            player.UniqueBonusGoodType = GoodType.Knowledge;
            player.NeighborhoodReputation = 7;
            player.ReputationHistory.Add(new ReputationEvent
            {
                Id = "rep_1",
                Round = 2,
                Delta = 3,
                ReasonKey = "reputation.community_help",
                ReasonArguments = new[] { "hospital" },
                Positive = true
            });

            BoardTile resource = source.Tiles.First(t => t.GoodType.HasValue);
            resource.TransformedAtRound = 6;
            resource.ColumnIndex = 2;
            resource.TransformedById = player.Id;
            resource.TransformedByName = player.Name;
            BoardTile special = source.Tiles.First(t => !t.GoodType.HasValue);
            special.TransformedAtRound = null;
            special.ColumnIndex = null;

            source.SpeculatorActionLogs.Add(new SpeculatorActionRecord
            {
                Id = "action_1",
                Round = 2,
                SpeculatorId = 1,
                Kind = SpeculatorActionKind.AttackPlayer,
                PreviousTileState = GoodState.Private,
                NextTileState = GoodState.Public,
                DeltaPoints = -2,
                DetentionRounds = 1,
                Details = "Ataque registrado"
            });
            source.ActiveCrisis = new UnexpectedCrisisEvent
            {
                Id = "crisis_1",
                Title = "Crisis hídrica",
                Description = "Escasez de agua",
                AffectedGoodType = GoodType.Environment,
                UnlockCostDelta = 2,
                TurnsRemaining = 1,
                TotalTurns = 3,
                Severity = CrisisSeverity.Critical,
                TriggeredAtRound = 2
            };
            source.ActiveWeatherEvent = new DynamicWeatherEvent
            {
                Id = "weather_1",
                Kind = DynamicWeatherEventKind.Heatwave,
                WeatherType = WeatherType.Drought,
                Title = "Ola de calor",
                AffectedTileIds = new System.Collections.Generic.List<int> { 2, 7 },
                AffectedTileNames = new System.Collections.Generic.List<string> { "Hospital", "Centro" },
                AffectedGoodTypes = new System.Collections.Generic.List<GoodType> { GoodType.Health },
                TurnsRemaining = 2,
                TotalTurns = 3,
                Severity = DynamicWeatherSeverity.Hazard
            };
            source.WeatherAdvancedConfig.EventFrequencyMultiplier = 1.35;
            source.WeatherAdvancedConfig.MinCooldownTurns = 4;
            source.WeatherMode = WeatherMode.Snow;
            source.WeatherIntensity = 0.63;
            source.NeighborhoodDecision = new NeighborhoodDecisionState
            {
                Id = "decision_1",
                I18nKey = "decision.community",
                TargetTileIds = new System.Collections.Generic.List<int> { 2, 7 },
                VotesCast = new System.Collections.Generic.List<string> { "player_a" },
                TrustAccumulated = 1.75,
                RequiredTrust = 2.5,
                RewardSummary = "Bien común"
            };

            uint expectedNextRandom = new DeterministicRandom(source.RandomState).NextUInt();
            string json = CommonspolyGameSaveCodec.Serialize(source);

            GameState restored;
            string error;
            Assert.IsTrue(CommonspolyGameSaveCodec.TryDeserialize(json, out restored, out error), error);

            Assert.AreEqual(source.Phase, restored.Phase);
            Assert.AreEqual(source.CurrentDiceRoll, restored.CurrentDiceRoll);
            Assert.AreEqual(source.Mode, restored.Mode);
            Assert.AreEqual(source.Ruleset, restored.Ruleset);
            Assert.AreEqual(source.RandomSeed, restored.RandomSeed);
            Assert.AreEqual(source.RandomState, restored.RandomState);
            Assert.AreEqual(expectedNextRandom, new DeterministicRandom(restored.RandomState).NextUInt());
            CollectionAssert.AreEqual(source.GlobalDeckIds, restored.GlobalDeckIds);
            CollectionAssert.AreEqual(source.SituationDeckIds, restored.SituationDeckIds);
            Assert.AreEqual(source.GlobalDeckCursor, restored.GlobalDeckCursor);
            Assert.AreEqual(source.SituationDeckCursor, restored.SituationDeckCursor);
            Assert.AreEqual(source.CurrentSituationCardId, restored.CurrentSituationCardId);
            Assert.IsTrue(restored.PendingAgoraVote);
            Assert.IsFalse(restored.PendingDetentionRescue);
            Assert.AreEqual(GoodType.Knowledge, restored.Players[0].UniqueBonusGoodType);
            Assert.AreEqual(1, restored.Players[0].ReputationHistory.Count);
            Assert.AreEqual(6, restored.Tiles.First(t => t.Id == resource.Id).TransformedAtRound);
            Assert.IsNull(restored.Tiles.First(t => t.Id == special.Id).ColumnIndex);
            Assert.AreEqual(GoodState.Private, restored.SpeculatorActionLogs[0].PreviousTileState);
            Assert.AreEqual(-2, restored.SpeculatorActionLogs[0].DeltaPoints);
            Assert.AreEqual(GoodType.Environment, restored.ActiveCrisis.AffectedGoodType);
            Assert.AreEqual("weather_1", restored.ActiveWeatherEvent.Id);
            Assert.AreEqual(1.35, restored.WeatherAdvancedConfig.EventFrequencyMultiplier, 0.0001);
            Assert.AreEqual(WeatherMode.Snow, restored.WeatherMode);
            Assert.AreEqual(0.63, restored.WeatherIntensity, 0.0001);
            CollectionAssert.AreEqual(new[] { "player_a" }, restored.NeighborhoodDecision.VotesCast);
        }

        [Test]
        public void JsonRoundTrip_PreservesNullValuesRatherThanConvertingThemToDefaults()
        {
            var source = CreateState();
            source.CurrentDiceRoll = null;
            source.LastWeatherKind = null;
            source.Players[0].UniqueBonusGoodType = null;
            source.Tiles.First(t => t.GoodType.HasValue).TransformedAtRound = null;
            source.Tiles.First(t => t.GoodType.HasValue).ColumnIndex = null;
            source.SpeculatorActionLogs.Add(new SpeculatorActionRecord
            {
                Id = "nullable_action",
                Kind = SpeculatorActionKind.Move,
                PreviousTileState = null,
                NextTileState = null,
                DeltaPoints = null,
                DetentionRounds = null
            });
            source.ActiveCrisis = new UnexpectedCrisisEvent
            {
                Id = "crisis_without_category",
                Severity = CrisisSeverity.Warning,
                AffectedGoodType = null
            };

            string json = CommonspolyGameSaveCodec.Serialize(source);
            GameState restored;
            string error;
            Assert.IsTrue(CommonspolyGameSaveCodec.TryDeserialize(json, out restored, out error), error);

            Assert.IsNull(restored.CurrentDiceRoll);
            Assert.IsNull(restored.LastWeatherKind);
            Assert.IsNull(restored.Players[0].UniqueBonusGoodType);
            Assert.IsNull(restored.Tiles.First(t => t.GoodType.HasValue).TransformedAtRound);
            Assert.IsNull(restored.Tiles.First(t => t.GoodType.HasValue).ColumnIndex);
            Assert.IsNull(restored.SpeculatorActionLogs[0].PreviousTileState);
            Assert.IsNull(restored.SpeculatorActionLogs[0].NextTileState);
            Assert.IsNull(restored.SpeculatorActionLogs[0].DeltaPoints);
            Assert.IsNull(restored.SpeculatorActionLogs[0].DetentionRounds);
            Assert.IsNull(restored.ActiveCrisis.AffectedGoodType);
        }

        [Test]
        public void JsonRoundTrip_PreservesPendingGlobalCardCatalogReference()
        {
            var source = CreateState();
            source.Phase = GamePhase.GlobalCard;
            source.CurrentGlobalCardId = source.GlobalDeckIds[0];
            string json = CommonspolyGameSaveCodec.Serialize(source);

            GameState restored;
            string error;
            Assert.IsTrue(CommonspolyGameSaveCodec.TryDeserialize(json, out restored, out error), error);
            Assert.AreEqual(GamePhase.GlobalCard, restored.Phase);
            Assert.AreEqual(source.CurrentGlobalCardId, restored.CurrentGlobalCardId);
        }

        [Test]
        public void Serialize_RejectsSituationTileDecisionWithoutItsCardId()
        {
            var source = CreateState();
            source.Phase = GamePhase.TileActionDecision;
            source.Players[source.ActivePlayerIndex].Position = 3;
            source.CurrentSituationCardId = null;

            Assert.Throws<System.InvalidOperationException>(() =>
                CommonspolyGameSaveCodec.Serialize(source));
        }

        [Test]
        public void Serialize_RejectsDecksWithMissingOrDuplicatedOfficialCards()
        {
            var source = CreateState();
            source.GlobalDeckIds[1] = source.GlobalDeckIds[0];

            Assert.Throws<System.InvalidOperationException>(() =>
                CommonspolyGameSaveCodec.Serialize(source));
        }

        [Test]
        public void JsonRoundTrip_PreservesPendingDetentionRescueAndSpeculatorTurn()
        {
            var source = CreateState();
            source.Phase = GamePhase.SpeculatorTurn;
            source.PendingDetentionRescue = true;
            source.PendingAgoraVote = false;

            string json = CommonspolyGameSaveCodec.Serialize(source);
            GameState restored;
            string error;
            Assert.IsTrue(CommonspolyGameSaveCodec.TryDeserialize(json, out restored, out error), error);
            Assert.AreEqual(GamePhase.SpeculatorTurn, restored.Phase);
            Assert.IsTrue(restored.PendingDetentionRescue);
            Assert.IsFalse(restored.PendingAgoraVote);
        }

        [Test]
        public void Serialize_RejectsRoundTransitionWithUnresolvedDecision()
        {
            var source = CreateState();
            source.Phase = GamePhase.RoundTransition;
            source.PendingAgoraVote = true;

            Assert.Throws<System.InvalidOperationException>(() =>
                CommonspolyGameSaveCodec.Serialize(source));
        }

        [Test]
        public void JsonRoundTrip_PreservesRoundTransitionCheckpoint()
        {
            var source = CreateState();
            source.Phase = GamePhase.RoundTransition;
            source.PendingDetentionRescue = false;

            string json = CommonspolyGameSaveCodec.Serialize(source);
            GameState restored;
            string error;
            Assert.IsTrue(CommonspolyGameSaveCodec.TryDeserialize(json, out restored, out error), error);
            Assert.AreEqual(GamePhase.RoundTransition, restored.Phase);
        }

        [Test]
        public void Deserialize_RejectsUnknownCurrentCardId()
        {
            var source = CreateState();
            source.Phase = GamePhase.GlobalCard;
            source.CurrentGlobalCardId = source.GlobalDeckIds[0];
            string json = CommonspolyGameSaveCodec.Serialize(source);
            json = json.Replace(
                "\"currentGlobalCardId\":\"" + source.CurrentGlobalCardId + "\"",
                "\"currentGlobalCardId\":\"g_missing_card\"");

            GameState restored;
            string error;
            Assert.IsFalse(CommonspolyGameSaveCodec.TryDeserialize(json, out restored, out error));
            Assert.IsNull(restored);
            Assert.AreEqual("SAVE_GLOBAL_CARD_UNKNOWN", error);
        }

        [Test]
        public void Deserialize_RejectsUnsupportedSchemaWithoutReturningPartialState()
        {
            string json = CommonspolyGameSaveCodec.Serialize(CreateState());
            json = json.Replace("\"schemaVersion\":1", "\"schemaVersion\":99");

            GameState restored;
            string error;
            Assert.IsFalse(CommonspolyGameSaveCodec.TryDeserialize(json, out restored, out error));
            Assert.IsNull(restored);
            Assert.AreEqual("SAVE_SCHEMA_UNSUPPORTED", error);
        }

        [Test]
        public void Deserialize_RejectsPlayerOutsideTheSavedBoard()
        {
            var source = CreateState();
            source.Players[0].Position = 999;
            string json = CommonspolyGameSaveCodec.Serialize(source);

            GameState restored;
            string error;
            Assert.IsFalse(CommonspolyGameSaveCodec.TryDeserialize(json, out restored, out error));
            Assert.IsNull(restored);
            Assert.AreEqual("SAVE_PLAYER_POSITION_INVALID", error);
        }

        [Test]
        public void Deserialize_RespectsAutoResumeFlagButAllowsExplicitForcedRestore()
        {
            string json = CommonspolyGameSaveCodec.Serialize(CreateState(), false);
            GameState restored;
            string error;

            Assert.IsFalse(CommonspolyGameSaveCodec.TryDeserialize(json, out restored, out error));
            Assert.IsNull(restored);
            Assert.AreEqual("SAVE_AUTO_RESUME_DISABLED", error);

            Assert.IsTrue(CommonspolyGameSaveCodec.TryDeserialize(json, out restored, out error, true), error);
            Assert.IsNotNull(restored);
        }

        [TestCase(GamePhase.DiceRolling)]
        [TestCase(GamePhase.MoveAnimating)]
        public void Deserialize_NormalizesTransientAnimationPhases(GamePhase transientPhase)
        {
            var source = CreateState();
            source.Phase = transientPhase;
            source.CurrentDiceRoll = 4;
            string json = CommonspolyGameSaveCodec.Serialize(source);

            GameState restored;
            string error;
            Assert.IsTrue(CommonspolyGameSaveCodec.TryDeserialize(json, out restored, out error), error);
            Assert.AreEqual(GamePhase.PlayerTurnReady, restored.Phase);
            Assert.IsNull(restored.CurrentDiceRoll);
        }

        [Test]
        public void SessionRestore_ReconstructsPendingNeighborhoodVote()
        {
            var state = CreateState();
            state.Phase = GamePhase.TileActionDecision;
            state.ActivePlayer.Position = 4;
            state.NeighborhoodDecision = new NeighborhoodDecisionState
            {
                Id = "decision_resume",
                TargetTileIds = new List<int> { 4 },
                VotesCast = new List<string>()
            };

            var root = new UnityEngine.GameObject("CommonspolyLocalSaveRestoreTest");
            try
            {
                var session = root.AddComponent<CommonspolyGameSession>();
                var stateProperty = typeof(CommonspolyGameSession).GetProperty("State");
                stateProperty.GetSetMethod(true).Invoke(session, new object[] { state });
                var restore = typeof(CommonspolyGameSession).GetMethod(
                    "RestorePendingChoiceFromState", BindingFlags.Instance | BindingFlags.NonPublic);
                restore.Invoke(session, null);

                Assert.AreEqual("NeighborhoodVote", session.PendingChoiceName);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void LocalStore_RejectsOnlineMatchesBecauseServerOwnsTheirState()
        {
            CommonspolyLocalSaveStore.Clear();
            var onlineState = CreateState();
            onlineState.Mode = GameMode.OnlineMultiplayer;

            string error;
            Assert.IsFalse(CommonspolyLocalSaveStore.TrySave(onlineState, out error));
            Assert.AreEqual("SAVE_ONLINE_SERVER_AUTHORITATIVE", error);
            Assert.IsFalse(CommonspolyLocalSaveStore.HasSave);
        }

        [Test]
        public void LocalStore_UsesPersistentDataPathAndRecoversPreviousCompleteCheckpoint()
        {
            CommonspolyLocalSaveStore.Clear();
            try
            {
                var first = CreateState();
                string error;
                Assert.IsTrue(CommonspolyLocalSaveStore.TrySave(first, out error), error);
                Assert.IsTrue(System.IO.File.Exists(CommonspolyLocalSaveStore.PrimarySavePath));

                var second = first.DeepClone();
                second.Round = 2;
                Assert.IsTrue(CommonspolyLocalSaveStore.TrySave(second, out error), error);
                Assert.IsTrue(System.IO.File.Exists(CommonspolyLocalSaveStore.BackupSavePath));

                System.IO.File.WriteAllText(CommonspolyLocalSaveStore.PrimarySavePath, "{ broken save");
                System.IO.File.WriteAllText(
                    CommonspolyLocalSaveStore.PrimarySavePath + ".tmp", "{ incomplete temporary save");
                GameState restored;
                Assert.IsTrue(CommonspolyLocalSaveStore.TryLoad(out restored, out error), error);
                Assert.AreEqual(1, restored.Round);
                Assert.IsTrue(System.IO.File.Exists(CommonspolyLocalSaveStore.PrimarySavePath));
            }
            finally
            {
                CommonspolyLocalSaveStore.Clear();
            }
        }

        [Test]
        public void LocalStore_PromotesCompleteTemporarySaveBeforeOlderBackupAfterInterruptedWrite()
        {
            CommonspolyLocalSaveStore.Clear();
            try
            {
                string error;
                var first = CreateState();
                Assert.IsTrue(CommonspolyLocalSaveStore.TrySave(
                    first, "ROUND_END", "Cierre de Ronda 1", false, out error), error);

                var second = first.DeepClone();
                second.Round = 2;
                Assert.IsTrue(CommonspolyLocalSaveStore.TrySave(
                    second, "CHECKPOINT", null, false, out error), error);

                var interrupted = second.DeepClone();
                interrupted.Round = 3;
                string temporaryJson = CommonspolyGameSaveCodec.Serialize(
                    interrupted, true, "CHECKPOINT", "Cierre de Ronda 1", 1, false);
                System.IO.File.WriteAllText(
                    CommonspolyLocalSaveStore.PrimarySavePath, "{ interrupted primary");
                System.IO.File.WriteAllText(
                    CommonspolyLocalSaveStore.PrimarySavePath + ".tmp", temporaryJson);

                GameState restored;
                CommonspolySaveMetadata metadata;
                Assert.IsTrue(CommonspolyLocalSaveStore.TryLoad(
                    out restored, out metadata, out error), error);
                Assert.AreEqual(3, restored.Round);
                Assert.AreEqual("CHECKPOINT", metadata.AutosaveReason);
                Assert.AreEqual("Cierre de Ronda 1", metadata.LastEndedTurnBy);
                Assert.AreEqual(1, metadata.AutosaveCount);
                Assert.IsTrue(System.IO.File.Exists(CommonspolyLocalSaveStore.PrimarySavePath));
                Assert.IsTrue(System.IO.File.Exists(CommonspolyLocalSaveStore.BackupSavePath));

                GameState primaryRestored;
                Assert.IsTrue(CommonspolyGameSaveCodec.TryDeserialize(
                    System.IO.File.ReadAllText(CommonspolyLocalSaveStore.PrimarySavePath),
                    out primaryRestored, out error), error);
                Assert.AreEqual(3, primaryRestored.Round);

                GameState backupRestored;
                Assert.IsTrue(CommonspolyGameSaveCodec.TryDeserialize(
                    System.IO.File.ReadAllText(CommonspolyLocalSaveStore.BackupSavePath),
                    out backupRestored, out error), error);
                Assert.AreEqual(1, backupRestored.Round);
            }
            finally
            {
                CommonspolyLocalSaveStore.Clear();
            }
        }

        [Test]
        public void LocalStore_RestoresMetadataFromTheBackupWhenPrimaryIsCorrupt()
        {
            CommonspolyLocalSaveStore.Clear();
            try
            {
                string error;
                var first = CreateRescuePendingState();
                Assert.IsTrue(CommonspolyLocalSaveStore.TrySave(
                    first, "ROUND_END", "Cierre de Ronda 4", true, out error), error);

                var second = first.DeepClone();
                second.Round = 5;
                Assert.IsTrue(CommonspolyLocalSaveStore.TrySave(
                    second, "CHECKPOINT", null, true, out error), error);

                System.IO.File.WriteAllText(
                    CommonspolyLocalSaveStore.PrimarySavePath, "{ corrupt");
                GameState restored;
                CommonspolySaveMetadata metadata;
                Assert.IsTrue(CommonspolyLocalSaveStore.TryLoad(
                    out restored, out metadata, out error), error);
                Assert.AreEqual(1, restored.Round);
                Assert.AreEqual("ROUND_END", metadata.AutosaveReason);
                Assert.AreEqual("Cierre de Ronda 4", metadata.LastEndedTurnBy);
                Assert.AreEqual(1, metadata.AutosaveCount);
                Assert.IsTrue(metadata.PendingRoundAdvance);
            }
            finally
            {
                CommonspolyLocalSaveStore.Clear();
            }
        }

        [Test]
        public void LocalStore_PreservesValidBackupWhenSavingOverCorruptPrimary()
        {
            CommonspolyLocalSaveStore.Clear();
            try
            {
                string error;
                var first = CreateState();
                Assert.IsTrue(CommonspolyLocalSaveStore.TrySave(
                    first, "ROUND_END", "Cierre de Ronda 1", false, out error), error);

                var second = first.DeepClone();
                second.Round = 2;
                Assert.IsTrue(CommonspolyLocalSaveStore.TrySave(
                    second, "CHECKPOINT", null, false, out error), error);

                System.IO.File.WriteAllText(
                    CommonspolyLocalSaveStore.PrimarySavePath, "{ corrupt primary");
                var third = second.DeepClone();
                third.Round = 3;
                Assert.IsTrue(CommonspolyLocalSaveStore.TrySave(
                    third, "CHECKPOINT", null, false, out error), error);

                string primaryJson = System.IO.File.ReadAllText(
                    CommonspolyLocalSaveStore.PrimarySavePath);
                string reason;
                string endedBy;
                int count;
                Assert.IsTrue(CommonspolyGameSaveCodec.TryReadMetadata(
                    primaryJson, out reason, out endedBy, out count));
                Assert.AreEqual("CHECKPOINT", reason);
                Assert.AreEqual("Cierre de Ronda 1", endedBy);
                Assert.AreEqual(1, count);
                Assert.IsTrue(System.IO.File.Exists(CommonspolyLocalSaveStore.BackupSavePath));

                // A second primary failure must still recover the original valid backup.
                System.IO.File.WriteAllText(
                    CommonspolyLocalSaveStore.PrimarySavePath, "{ corrupt again");
                GameState restored;
                CommonspolySaveMetadata metadata;
                Assert.IsTrue(CommonspolyLocalSaveStore.TryLoad(
                    out restored, out metadata, out error), error);
                Assert.AreEqual(1, restored.Round);
                Assert.AreEqual("ROUND_END", metadata.AutosaveReason);
                Assert.AreEqual("Cierre de Ronda 1", metadata.LastEndedTurnBy);
                Assert.AreEqual(1, metadata.AutosaveCount);
            }
            finally
            {
                CommonspolyLocalSaveStore.Clear();
            }
        }

        [Test]
        public void LocalStore_RejectsPendingRoundAdvanceWhenStateHasNoPendingRescue()
        {
            CommonspolyLocalSaveStore.Clear();
            try
            {
                string error;
                Assert.IsFalse(CommonspolyLocalSaveStore.TrySave(
                    CreateState(), "CHECKPOINT", null, true, out error));
                Assert.AreEqual("SAVE_PENDING_ROUND_ADVANCE_STATE_MISMATCH", error);
                Assert.IsFalse(CommonspolyLocalSaveStore.HasSave);
            }
            finally
            {
                CommonspolyLocalSaveStore.Clear();
            }
        }

        [Test]
        public void LocalStore_RejectsAnInvalidNewCheckpointWithoutReplacingTheLastGoodSave()
        {
            CommonspolyLocalSaveStore.Clear();
            try
            {
                var good = CreateState();
                string error;
                Assert.IsTrue(CommonspolyLocalSaveStore.TrySave(good, out error), error);

                var invalid = good.DeepClone();
                invalid.Round = 0;
                Assert.IsFalse(CommonspolyLocalSaveStore.TrySave(invalid, out error));

                GameState restored;
                Assert.IsTrue(CommonspolyLocalSaveStore.TryLoad(out restored, out error), error);
                Assert.AreEqual(1, restored.Round);
            }
            finally
            {
                CommonspolyLocalSaveStore.Clear();
            }
        }

        [Test]
        public void LocalStore_MigratesThePreviousPlayerPrefsSaveToPersistentFile()
        {
            CommonspolyLocalSaveStore.Clear();
            try
            {
                var source = CreateState();
                string legacyJson = CommonspolyGameSaveCodec.Serialize(source);
                UnityEngine.PlayerPrefs.SetString(
                    CommonspolyLocalSaveStore.LegacyPlayerPrefsKey, legacyJson);
                UnityEngine.PlayerPrefs.Save();

                GameState restored;
                string error;
                Assert.IsTrue(CommonspolyLocalSaveStore.TryLoad(out restored, out error), error);
                Assert.AreEqual(source.RandomState, restored.RandomState);
                Assert.IsTrue(System.IO.File.Exists(CommonspolyLocalSaveStore.PrimarySavePath));
                Assert.IsFalse(UnityEngine.PlayerPrefs.HasKey(
                    CommonspolyLocalSaveStore.LegacyPlayerPrefsKey));
            }
            finally
            {
                CommonspolyLocalSaveStore.Clear();
            }
        }

        [Test]
        public void LocalStore_MigratesLegacyAutosaveMetadataWithoutLosingIt()
        {
            CommonspolyLocalSaveStore.Clear();
            try
            {
                var source = CreateState();
                string legacyJson = CommonspolyGameSaveCodec.Serialize(
                    source, true, "ROUND_END", "Fin Ronda 6", 12, true);
                UnityEngine.PlayerPrefs.SetString(
                    CommonspolyLocalSaveStore.LegacyPlayerPrefsKey, legacyJson);
                UnityEngine.PlayerPrefs.Save();

                GameState restored;
                CommonspolySaveMetadata metadata;
                string error;
                Assert.IsTrue(CommonspolyLocalSaveStore.TryLoad(
                    out restored, out metadata, out error), error);
                Assert.AreEqual(source.RandomState, restored.RandomState);
                Assert.AreEqual("ROUND_END", metadata.AutosaveReason);
                Assert.AreEqual("Fin Ronda 6", metadata.LastEndedTurnBy);
                Assert.AreEqual(12, metadata.AutosaveCount);
                Assert.IsTrue(metadata.PendingRoundAdvance);
                Assert.IsTrue(System.IO.File.Exists(CommonspolyLocalSaveStore.PrimarySavePath));
                Assert.IsFalse(UnityEngine.PlayerPrefs.HasKey(
                    CommonspolyLocalSaveStore.LegacyPlayerPrefsKey));
            }
            finally
            {
                CommonspolyLocalSaveStore.Clear();
            }
        }

        [Test]
        public void LocalStore_FileBackendCanStoreMoreThanOneMegabyte()
        {
            CommonspolyLocalSaveStore.Clear();
            try
            {
                var source = CreateState();
                source.Players[0].Bio = new string('x', 1024 * 1024 + 128);

                string error;
                Assert.IsTrue(CommonspolyLocalSaveStore.TrySave(source, out error), error);
                var info = new System.IO.FileInfo(CommonspolyLocalSaveStore.PrimarySavePath);
                Assert.Greater(info.Length, 1024 * 1024);

                GameState restored;
                Assert.IsTrue(CommonspolyLocalSaveStore.TryLoad(out restored, out error), error);
                Assert.AreEqual(source.Players[0].Bio.Length, restored.Players[0].Bio.Length);
            }
            finally
            {
                CommonspolyLocalSaveStore.Clear();
            }
        }

        [Test]
        public void Codec_RoundTripsAutosaveMetadataAndDefaultsLegacyMetadata()
        {
            var state = CreateState();
            string json = CommonspolyGameSaveCodec.Serialize(
                state, true, "ROUND_END", "Federico", 7);
            string reason;
            string endedBy;
            int count;
            bool pendingRoundAdvance;
            Assert.IsTrue(CommonspolyGameSaveCodec.TryReadMetadata(
                json, out reason, out endedBy, out count, out pendingRoundAdvance));
            Assert.AreEqual("ROUND_END", reason);
            Assert.AreEqual("Federico", endedBy);
            Assert.AreEqual(7, count);
            Assert.IsFalse(pendingRoundAdvance);

            var rescueState = CreateRescuePendingState();
            string pendingJson = CommonspolyGameSaveCodec.Serialize(
                rescueState, true, "CHECKPOINT", null, 7, true);
            Assert.IsTrue(CommonspolyGameSaveCodec.TryReadMetadata(
                pendingJson, out reason, out endedBy, out count, out pendingRoundAdvance));
            Assert.IsTrue(pendingRoundAdvance);

            string inconsistentPendingJson = CommonspolyGameSaveCodec.Serialize(
                state, true, "CHECKPOINT", null, 7, true);
            Assert.IsFalse(CommonspolyGameSaveCodec.TryReadMetadata(
                inconsistentPendingJson, out reason, out endedBy, out count,
                out pendingRoundAdvance));

            string legacyJson = CommonspolyGameSaveCodec.Serialize(state);
            Assert.IsTrue(CommonspolyGameSaveCodec.TryReadMetadata(
                legacyJson, out reason, out endedBy, out count));
            Assert.AreEqual("CHECKPOINT", reason);
            Assert.IsNull(endedBy);
            Assert.AreEqual(0, count);
        }

        [Test]
        public void LocalStore_IncrementsOnlySemanticAutosavesAndPreservesMetadataOnCheckpoint()
        {
            CommonspolyLocalSaveStore.Clear();
            try
            {
                string error;
                string reason;
                string endedBy;
                int count;
                var state = CreateState();
                Assert.IsTrue(CommonspolyLocalSaveStore.TrySave(
                    state, "CHECKPOINT", null, out error), error);
                Assert.IsTrue(CommonspolyLocalSaveStore.TrySave(
                    state, "TURN_END", "Jugador Uno", out error), error);
                Assert.IsTrue(CommonspolyLocalSaveStore.TrySave(
                    state, "CHECKPOINT", null, out error), error);

                string checkpointJson = System.IO.File.ReadAllText(
                    CommonspolyLocalSaveStore.PrimarySavePath);
                Assert.IsTrue(CommonspolyGameSaveCodec.TryReadMetadata(
                    checkpointJson, out reason, out endedBy, out count));
                Assert.AreEqual("CHECKPOINT", reason);
                Assert.AreEqual("Jugador Uno", endedBy);
                Assert.AreEqual(1, count);

                Assert.IsTrue(CommonspolyLocalSaveStore.TrySave(
                    state, "ROUND_END", "Cierre de Ronda 1", out error), error);

                string json = System.IO.File.ReadAllText(
                    CommonspolyLocalSaveStore.PrimarySavePath);
                Assert.IsTrue(CommonspolyGameSaveCodec.TryReadMetadata(
                    json, out reason, out endedBy, out count));
                Assert.AreEqual("ROUND_END", reason);
                Assert.AreEqual("Cierre de Ronda 1", endedBy);
                Assert.AreEqual(2, count);
            }
            finally
            {
                CommonspolyLocalSaveStore.Clear();
            }
        }

        [Test]
        public void LocalStore_SaveLoadAndClearUsePersistentFileSlot()
        {
            CommonspolyLocalSaveStore.Clear();
            try
            {
                string error;
                Assert.IsTrue(CommonspolyLocalSaveStore.TrySave(CreateState(), out error), error);
                Assert.IsTrue(CommonspolyLocalSaveStore.HasSave);
                GameState restored;
                Assert.IsTrue(CommonspolyLocalSaveStore.TryLoad(out restored, out error), error);
                Assert.AreEqual(918273u, restored.RandomSeed);
                CommonspolyLocalSaveStore.Clear();
                Assert.IsFalse(CommonspolyLocalSaveStore.HasSave);
            }
            finally
            {
                CommonspolyLocalSaveStore.Clear();
            }
        }
    }
}
