using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Commonspoly.Core.Data;
using Commonspoly.Core.Domain;
using Commonspoly.Core.Rules;
using Commonspoly.Core.Networking;
using Commonspoly.Presentation.Board;
using UnityEngine;

namespace Commonspoly.Presentation
{
    /// <summary>
    /// Keyboard/mouse playable vertical slice used to validate the domain engine in Unity.
    /// It is intentionally a prototype UI; production UI, accessibility, controller input and
    /// network authority remain separate tasks.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CommonspolyGameSession : MonoBehaviour
    {
        private enum PendingChoice
        {
            None, Resource, Situation, Bureaucracy, Crowdfunding, Tragedy, Rescue, AgoraVote, NeighborhoodVote
        }

        [SerializeField, Range(2, 8)] private int playerCount = 4;
        [SerializeField, Range(0, 3)] private int speculatorCount = 2;
        [SerializeField] private uint randomSeed = 20261207;
        [SerializeField] private GameMode gameMode = GameMode.Solo;
        [SerializeField] private DifficultyLevel difficulty = DifficultyLevel.InTransition;
        [SerializeField] private RulesetMode ruleset = RulesetMode.Official;
        [SerializeField] private WeatherMode weatherMode = WeatherMode.Auto;
        [SerializeField, Range(0.2f, 1f)] private float weatherIntensity = 0.85f;

        public GameState State { get; private set; }
        public bool IsPaused { get; private set; }
        public bool HasPreservedLocalSave => _localSaveWritesBlocked;
        public event Action<GameState> StateChanged;

        public string NetworkActiveModal
        {
            get
            {
                if (State != null && State.Phase == GamePhase.GlobalCard) return "GLOBAL_CARD";
                switch (_pendingChoice)
                {
                    case PendingChoice.Situation: return "SITUATION_CARD";
                    case PendingChoice.Bureaucracy: return "BUREAUCRACY";
                    case PendingChoice.Crowdfunding: return "CROWDFUNDING";
                    case PendingChoice.Tragedy: return "TRAGEDY_VOTE";
                    case PendingChoice.Rescue: return "DETENTION_RESCUE";
                    case PendingChoice.AgoraVote: return "AGORA_INSURRECTION";
                    case PendingChoice.NeighborhoodVote: return "NEIGHBORHOOD_DECISION";
                    default: return "NONE";
                }
            }
        }

        private readonly IGameRules _rules = new BasicGameRules();
        private readonly HashSet<int> _tragedySelection = new HashSet<int>();
        private CommonspolyBoardView3D _board;
        private CommonspolyHudView _hud;
        private PendingChoice _pendingChoice;
        private string _status = "Partida preparada.";
        private string _statusMessageKey;
        private string[] _statusMessageArguments;
        private List<RuleMessage> _statusAdditionalMessages = new List<RuleMessage>();
        private string _lastCardText = string.Empty;
        private string _lastPresentedSituationCardId = string.Empty;
        private string _lastPresentedGlobalCardId = string.Empty;
        private Vector2 _scroll;
        private Vector2 _actionScroll;
        private int _donationAmount = 1;
        private float _nextBotActionTime;
        private bool _onlineReplica;
        private CommonspolyNetworkGameBridge _networkBridge;
        private bool _networkActionPending;
        private string _pendingNetworkActionId;

        private void Start()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            CommonspolyPersistentStorageBootstrap.EnsureInitialized(
                this, OnPersistentStorageInitialized);
#else
            InitializeSession();
#endif
        }

        private void OnPersistentStorageInitialized(string error)
        {
            if (!string.IsNullOrEmpty(error))
            {
                _localStorageUnavailable = true;
                Debug.LogError(
                    "Commonspoly could not initialize WebGL persistent storage: " + error);
            }
            InitializeSession();
        }

        private void InitializeSession()
        {
            GameMode configuredMode = gameMode;
            int configuredPlayerCount = playerCount;
            int configuredHumanPlayerCount = -1;
            DifficultyLevel configuredDifficulty = difficulty;
            bool forceResumeSavedGame = false;
            CommonspolyGameLaunchOptions launchOptions;
            if (CommonspolyGameLaunchConfiguration.TryConsume(out launchOptions))
            {
                configuredMode = launchOptions.Mode;
                configuredPlayerCount = launchOptions.PlayerCount;
                configuredHumanPlayerCount = launchOptions.HumanPlayerCount;
                configuredDifficulty = launchOptions.Difficulty;
                forceResumeSavedGame = launchOptions.ForceResumeSavedGame;
            }

            var config = new NewGameConfig
            {
                Seed = randomSeed,
                Mode = configuredMode,
                PlayerCount = configuredPlayerCount,
                HumanPlayerCount = configuredHumanPlayerCount,
                SpeculatorCount = speculatorCount,
                Difficulty = configuredDifficulty,
                Ruleset = ruleset
            };

            GameState restoredState = null;
            CommonspolySaveMetadata restoredMetadata = new CommonspolySaveMetadata
            {
                AutosaveReason = "CHECKPOINT"
            };
            string restoreError = null;
            bool hadLocalSave = configuredMode != GameMode.OnlineMultiplayer &&
                CommonspolyLocalSaveStore.HasSave;
            bool loadedLocalSave = hadLocalSave &&
                CommonspolyLocalSaveStore.TryLoad(
                    out restoredState, out restoredMetadata, out restoreError, forceResumeSavedGame);
            bool restoredLocalGame = loadedLocalSave &&
                restoredState.Mode == configuredMode &&
                restoredState.Phase != GamePhase.Title &&
                restoredState.Phase != GamePhase.Setup;

            if (restoredLocalGame)
            {
                State = restoredState;
                _pendingRoundAdvance = restoredMetadata.PendingRoundAdvance ||
                    (State.Phase == GamePhase.SpeculatorTurn && State.PendingDetentionRescue);
                RestorePendingChoiceFromState();
                SetStatus("Partida local restaurada desde el último autoguardado.");
            }
            else
            {
                // Never overwrite a prior save merely because it is malformed,
                // has auto-resume disabled, or belongs to another local mode.
                _localSaveWritesBlocked = hadLocalSave;
                State = _rules.CreateNewGame(config);
                State.WeatherMode = weatherMode;
                State.WeatherIntensity = weatherIntensity;
                if (hadLocalSave)
                    SetStatus(loadedLocalSave
                        ? "Hay una partida guardada de otro modo. Se conserva sin sobrescribir."
                        : "No se pudo reanudar la partida guardada (" +
                            (restoreError ?? "SAVE_RESTORE_REJECTED") +
                            "). Se conserva el archivo original.");
            }

            _board = GetComponent<CommonspolyBoardView3D>();
            if (_board == null) _board = gameObject.AddComponent<CommonspolyBoardView3D>();
            _board.TileSelected -= HandleBoardTileSelected;
            _board.TileSelected += HandleBoardTileSelected;
            _hud = GetComponent<CommonspolyHudView>();
            if (_hud == null) _hud = gameObject.AddComponent<CommonspolyHudView>();
            _hud.Initialize(this);
            if (_localStorageUnavailable)
                SetStatus(
                    "El almacenamiento persistente del navegador no está disponible; esta partida no se guardará.");
            RefreshView();
            // Commit the initial checkpoint too, which also completes legacy-save
            // migration and requests the first IDBFS sync for WebGL.
            SaveLocalCheckpoint(true);
        }

        private void RestorePendingChoiceFromState()
        {
            _pendingChoice = PendingChoice.None;
            _tragedySelection.Clear();
            _donationAmount = 1;
            if (State == null) return;

            if (State.PendingAgoraVote)
            {
                _pendingChoice = PendingChoice.AgoraVote;
                return;
            }
            if (State.PendingDetentionRescue)
            {
                _pendingChoice = PendingChoice.Rescue;
                return;
            }
            if (State.Phase != GamePhase.TileActionDecision) return;

            if (!string.IsNullOrEmpty(State.CurrentSituationCardId))
            {
                _pendingChoice = PendingChoice.Situation;
                return;
            }

            PlayerState activePlayer = State.ActivePlayer;
            BoardTile activeTile = activePlayer == null || State.Tiles == null
                ? null
                : State.Tiles.FirstOrDefault(tile => tile.Id == activePlayer.Position);

            // A pending neighborhood referendum takes precedence over the ordinary
            // resource action on the same polling-station tile.
            if (State.NeighborhoodDecision != null && activePlayer != null &&
                NeighborhoodDecisionRules.IsAtPollingStation(State, activePlayer) &&
                State.NeighborhoodDecision.VotesCast != null &&
                !State.NeighborhoodDecision.VotesCast.Contains(activePlayer.Id))
            {
                _pendingChoice = PendingChoice.NeighborhoodVote;
                return;
            }

            if (activeTile != null &&
                (activeTile.Category == TileCategory.Resource ||
                 activeTile.Category == TileCategory.AgoraEntry))
            {
                _pendingChoice = PendingChoice.Resource;
                return;
            }

            if (activeTile != null)
            {
                switch (activeTile.SpecialType)
                {
                    case SpecialTileType.Bureaucracy:
                        _pendingChoice = PendingChoice.Bureaucracy;
                        return;
                    case SpecialTileType.Crowdfunding:
                        _pendingChoice = PendingChoice.Crowdfunding;
                        return;
                    case SpecialTileType.TragedyOfCommons:
                        _pendingChoice = PendingChoice.Tragedy;
                        return;
                }
            }

        }

        /// <summary>
        /// Explicitly discard an incompatible or corrupt local save and enable
        /// autosaving for the newly started local session.
        /// </summary>
        public void UiDiscardPreservedLocalSave()
        {
            if (!_localSaveWritesBlocked) return;
            CommonspolyLocalSaveStore.Clear();
            _localSaveWritesBlocked = false;
            SaveLocalCheckpoint(true);
            SetStatus("Se descartó la partida guardada anterior. Esta partida ya tiene autoguardado.");
            RefreshView();
        }

        private void SaveLocalCheckpoint(
            bool flush = false,
            string autosaveReason = "CHECKPOINT",
            string lastEndedTurnBy = null)
        {
            if (_localSaveWritesBlocked || _localStorageUnavailable ||
                State == null || _onlineReplica || _networkLaunchPending ||
                State.Mode == GameMode.OnlineMultiplayer ||
                State.Phase == GamePhase.Title || State.Phase == GamePhase.Setup)
                return;

            string saveError;
            if (!CommonspolyLocalSaveStore.TrySave(
                State, autosaveReason, lastEndedTurnBy, _pendingRoundAdvance, out saveError))
                Debug.LogWarning("Commonspoly local autosave failed: " + saveError);
            if (flush) CommonspolyLocalSaveStore.Flush(gameObject.name);
        }

        /// <summary>Receives completion/errors from the WebGL IDBFS synchronization plugin.</summary>
        [UnityEngine.Scripting.Preserve]
        public void OnWebGlStorageSyncComplete(string result)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (!string.IsNullOrEmpty(result))
                Debug.LogError("Commonspoly WebGL save synchronization failed: " + result);
#endif
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) SaveLocalCheckpoint(true);
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) SaveLocalCheckpoint(true);
        }

        private void OnApplicationQuit()
        {
            SaveLocalCheckpoint(true);
        }

        private void Update()
        {
            if (State == null || State.Phase == GamePhase.GameOver || IsPaused ||
                _onlineReplica || _networkLaunchPending) return;

            // A crash may occur after the final speculator action set RoundTransition
            // but before the UI calls FinishRound. Complete that idempotent boundary on resume.
            if (State.Phase == GamePhase.RoundTransition)
            {
                FinishRound();
                return;
            }

            if (State.PendingAgoraVote)
                _pendingChoice = PendingChoice.AgoraVote;
            else if (State.PendingDetentionRescue)
                _pendingChoice = PendingChoice.Rescue;

            if (_pendingChoice == PendingChoice.None &&
                State.Phase == GamePhase.GlobalCard)
            {
                // Global cards are acknowledged by the table, not by the active pawn.
                return;
            }

            if (_pendingChoice != PendingChoice.None)
            {
                if (IsBotDecision() && Time.unscaledTime >= _nextBotActionTime)
                {
                    _nextBotActionTime = Time.unscaledTime + 0.45f;
                    ProcessBotDecision();
                }
                return;
            }

            if (State.Phase == GamePhase.PlayerTurnReady &&
                State.ActivePlayer != null &&
                State.ActivePlayer.Controller == ControllerType.Bot &&
                Time.unscaledTime >= _nextBotActionTime)
            {
                _nextBotActionTime = Time.unscaledTime + 0.55f;
                ProcessBotTurn();
            }
        }

        private bool _networkLaunchPending;
        private bool _localSaveWritesBlocked;
        private bool _localStorageUnavailable;
        private bool _pendingRoundAdvance;

        /// <summary>
        /// Builds the official online match state from a waiting room and returns
        /// its first PLAYING snapshot. The game loop is paused until Firestore
        /// confirms the atomic room transition.
        /// </summary>
        public bool UiPrepareOnlineLaunch(
            NetworkRoomDescriptor room,
            uint seed,
            out NetworkGameSnapshot initialSnapshot,
            out string rejection)
        {
            initialSnapshot = null;
            rejection = null;
            if (room == null)
            {
                rejection = "ROOM_DESCRIPTOR_MISSING";
                return false;
            }
            if (room.Status != NetworkRoomStatus.Waiting)
            {
                rejection = "ROOM_NOT_WAITING";
                return false;
            }

            GameState onlineState;
            if (!CommonspolyFirestoreRoomProvisioning.TryCreateLaunchGameState(
                room, seed, out onlineState, out rejection))
                return false;

            try
            {
                initialSnapshot = CommonspolySnapshotMapper.Create(
                    onlineState, room, room.StateVersion + 1);
            }
            catch (Exception exception)
            {
                initialSnapshot = null;
                rejection = "ONLINE_LAUNCH_SNAPSHOT_FAILED: " + exception.Message;
                return false;
            }

            State = onlineState;
            _pendingChoice = PendingChoice.None;
            _tragedySelection.Clear();
            _onlineReplica = false;
            _networkLaunchPending = true;
            SetStatus("Preparando partida online; esperando confirmación del servidor.");
            _nextBotActionTime = Time.unscaledTime + 0.5f;
            RefreshView();
            return true;
        }

        public void UiSetNetworkLaunchPending(bool pending)
        {
            if (_networkLaunchPending == pending) return;
            _networkLaunchPending = pending;
            if (!pending)
                SetStatus("Partida online iniciada.");
            RefreshView();
        }

        public void UiRestoreNetworkLaunchState(GameState previousState)
        {
            if (previousState != null)
                State = previousState;
            _networkLaunchPending = false;
            _onlineReplica = false;
            _pendingChoice = PendingChoice.None;
            _tragedySelection.Clear();
            SetStatus("No se pudo iniciar la partida online. La sala sigue en espera.");
            RefreshView();
        }

        private bool IsBotDecision()
        {
            if (State == null) return false;
            if (_pendingChoice == PendingChoice.AgoraVote)
                return State.Players.All(p => p.Controller == ControllerType.Bot);
            if (_pendingChoice == PendingChoice.Rescue)
                return State.Players.All(p => p.Controller == ControllerType.Bot);
            return State.ActivePlayer != null && State.ActivePlayer.Controller == ControllerType.Bot;
        }

        private void ProcessBotTurn()
        {
            var player = State.ActivePlayer;
            if (player == null) return;

            // The original cooperative bot attempts to rescue a detained teammate before acting.
            var detainedTeammate = State.Players.FirstOrDefault(p => p.IsDetained && p.Id != player.Id);
            if (detainedTeammate != null)
            {
                var bailPerRound = ReputationRules.GetEffectiveBailCostPerRound(
                    detainedTeammate, player, State.Ruleset);
                var totalBail = detainedTeammate.DetentionRoundsLeft * bailPerRound;
                if (player.Wellness > totalBail + 2)
                {
                    var rescue = TurnCycleRules.ResolveInTurnRescue(State, player.Id, detainedTeammate.Id);
                    if (rescue.Success)
                    {
                        State = rescue.State;
                        SetStructuredStatus(rescue.Message, rescue.MessageKey, rescue.MessageArguments);
                        player = State.ActivePlayer;
                    }
                }
            }

            if (BotDecisionRules.ShouldWaitInAgora(player))
            {
                ApplyTurnFlow(_rules.StayInAgora(State));
                return;
            }

            var shortcut = AgoraRules.TryBotShortcut(State);
            if (shortcut.Success)
            {
                State = shortcut.State;
                SetStructuredStatus(shortcut.Message, shortcut.MessageKey, shortcut.MessageArguments);
                if (State.PendingAgoraVote)
                    _pendingChoice = PendingChoice.AgoraVote;
                else if (State.Phase == GamePhase.RoundTransition)
                    FinishRound();
                RefreshView();
                return;
            }

            RollActivePlayer();
        }

        private void RollActivePlayer()
        {
            var result = _rules.TryRollAndMove(State);
            if (!result.Success)
            {
                SetStatus(result.Message);
                return;
            }

            State = result.State;
            if (result.Movement == null)
            {
                SetStructuredStatus(result.Message, result.MessageKey,
                    result.MessageArguments, result.AdditionalMessages);
                if (State.PendingDetentionRescue)
                    _pendingChoice = PendingChoice.Rescue;
                else if (State.Phase == GamePhase.RoundTransition)
                    FinishRoundPreservingNotices(result.AdditionalMessages);
                RefreshView();
                return;
            }

            SetStructuredStatus(result.Message + " Dado: " + result.Movement.DiceValue +
                " · destino: " + result.Movement.ToPosition + ".",
                result.MessageKey, result.MessageArguments, result.AdditionalMessages);

            if (_board != null)
                _board.PlayDiceRoll(result.Movement.DiceValue);

            if (result.Movement.EnteredAgora)
            {
                ApplyTurnFlow(_rules.ResolveAgoraArrival(State));
                return;
            }

            ResolveLanding();
        }

        private void ResolveLanding()
        {
            var activePlayer = State.ActivePlayer;
            var decision = State.NeighborhoodDecision;
            if (decision != null && activePlayer != null &&
                !decision.VotesCast.Contains(activePlayer.Id) &&
                NeighborhoodDecisionRules.IsAtPollingStation(State, activePlayer))
            {
                if (activePlayer.Controller == ControllerType.Bot)
                {
                    var botVote = NeighborhoodDecisionRules.CastCurrentPlayerVote(State);
                    if (botVote.Success)
                    {
                        State = botVote.State;
                        SetStructuredStatus(botVote.Message, botVote.MessageKey, botVote.MessageArguments);
                        if (State.Phase == GamePhase.GameOver)
                        {
                            RefreshView();
                            return;
                        }
                    }
                }
                else
                {
                    _pendingChoice = PendingChoice.NeighborhoodVote;
                    SetStructuredStatus(
                        "Llegaste a una urna vecinal. Tu reputación determina el peso de tu voto.",
                        "session.status.polling_station", null);
                    RefreshView();
                    return;
                }
            }

            ApplyTurnFlow(_rules.ResolvePlayerLanding(State));
            if (_pendingChoice == PendingChoice.Crowdfunding)
                _donationAmount = 1;
        }

        private void ProcessBotDecision()
        {
            switch (_pendingChoice)
            {
                case PendingChoice.Resource:
                    ResolveResourceDecision(BotDecisionRules.ShouldUnlockCurrentResource(State));
                    break;

                case PendingChoice.Situation:
                    ResolveSituationCard();
                    break;

                case PendingChoice.Bureaucracy:
                    var bureaucracyTarget = BotDecisionRules.ChooseBureaucracyTarget(State);
                    var bureaucracyCost = ReputationRules.GetEffectiveBureaucracyCost(State.ActivePlayer, State.Ruleset);
                    if (bureaucracyTarget.HasValue && State.ActivePlayer.Wellness > bureaucracyCost + 1)
                        ResolveBureaucracy(bureaucracyTarget.Value);
                    else
                        AdvanceTurn();
                    break;

                case PendingChoice.Crowdfunding:
                    var recipient = BotDecisionRules.ChooseCrowdfundingRecipient(State);
                    if (State.ActivePlayer.Wellness > 4 && !string.IsNullOrEmpty(recipient))
                        ResolveCrowdfunding(recipient, 1);
                    else
                        AdvanceTurn();
                    break;

                case PendingChoice.Tragedy:
                    var candidates = State.Tiles
                        .Where(t => t.State == GoodState.Common && t.Category != TileCategory.InalienableCommon)
                        .Select(t => t.Id)
                        .ToList();
                    var targets = BotDecisionRules.ChooseTragedyTargets(State, candidates);
                    ResolveTragedy(targets);
                    break;

                case PendingChoice.AgoraVote:
                    ResolveAgoraVote(BotDecisionRules.ChooseAgoraCategory(State));
                    break;

                case PendingChoice.NeighborhoodVote:
                    ResolveNeighborhoodVote();
                    break;

                case PendingChoice.Rescue:
                    var rescue = FindAffordableRescue();
                    if (rescue.HasValue)
                        ResolveRescue(rescue.Value.Item1, rescue.Value.Item2);
                    else
                        SkipRescue();
                    break;
            }
        }

        private void ResolveResourceDecision(bool unlock)
        {
            ApplyTurnFlow(_rules.ResolveResourceDecision(State, unlock));
        }

        private void ResolveSituationCard()
        {
            ApplyTurnFlow(_rules.ResolveSituationCard(State));
        }

        private void ResolveBureaucracy(int tileId)
        {
            ApplyTurnFlow(_rules.ResolveBureaucracy(State, tileId));
        }

        private void ResolveCrowdfunding(string recipientId, int amount)
        {
            ApplyTurnFlow(_rules.ResolveCrowdfunding(State, recipientId, amount));
        }

        private void ResolveTragedy(IReadOnlyCollection<int> targets)
        {
            var result = _rules.ResolveTragedyVote(State, targets);
            if (!result.Success)
            {
                SetStatus(result.Message);
                RefreshView();
                return;
            }
            _tragedySelection.Clear();
            ApplyTurnFlow(result);
        }

        private void ResolveAgoraVote(GoodType category)
        {
            ApplyTurnFlow(_rules.ResolveAgoraVote(State, category));
        }

        private void TriggerNeighborhoodDecision()
        {
            if (State == null || State.NeighborhoodDecision != null) return;
            State = NeighborhoodDecisionRules.Create(State);
            SetStructuredStatus(
                "Referéndum vecinal convocado. Las urnas habilitadas son las casillas 4, 14, 24 y 31.",
                "session.status.referendum_created", null);
            RefreshView();
        }

        private void ResolveNeighborhoodVote()
        {
            var phaseBeforeVote = State.Phase;
            var vote = NeighborhoodDecisionRules.CastCurrentPlayerVote(State);
            if (!vote.Success)
            {
                SetStructuredStatus(vote.Message, vote.MessageKey, vote.MessageArguments);
                return;
            }
            State = vote.State;
            SetStructuredStatus(vote.Message, vote.MessageKey, vote.MessageArguments);
            _pendingChoice = PendingChoice.None;
            if (State.Phase == GamePhase.GameOver)
            {
                RefreshView();
                return;
            }
            if (phaseBeforeVote == GamePhase.TileActionDecision)
                ResolveLanding();
            else
                RefreshView();
        }

        private void ResolveRescue(string rescuerId, string victimId)
        {
            ApplyTurnFlow(_rules.ResolveDetentionRescue(State, rescuerId, victimId));
            _pendingRoundAdvance = State != null &&
                State.Phase == GamePhase.SpeculatorTurn && State.PendingDetentionRescue;
            SaveLocalCheckpoint();
        }

        private void SkipRescue()
        {
            ApplyTurnFlow(_rules.SkipDetentionRescue(State));
            _pendingRoundAdvance = State != null &&
                State.Phase == GamePhase.SpeculatorTurn && State.PendingDetentionRescue;
            SaveLocalCheckpoint();
        }

        private void AdvanceTurn()
        {
            if (State == null || State.Phase == GamePhase.GameOver) return;
            string endedTurnBy = State.Phase == GamePhase.SpeculatorTurn
                ? "Especuladores"
                : (State.ActivePlayer == null ? null : State.ActivePlayer.Name);
            var result = _rules.TryAdvanceTurn(State);
            if (!result.Success)
            {
                SetStatus(result.Message);
                RefreshView();
                return;
            }
            State = result.State;
            _pendingRoundAdvance = State.Phase == GamePhase.SpeculatorTurn &&
                State.PendingDetentionRescue;
            SetStructuredStatus(result.Message, result.MessageKey,
                result.MessageArguments, result.AdditionalMessages);
            SaveLocalCheckpoint(false, "TURN_END", endedTurnBy);
            if (State.Phase == GamePhase.RoundTransition)
                FinishRoundPreservingNotices(result.AdditionalMessages);
            else if (State.PendingDetentionRescue)
                _pendingChoice = PendingChoice.Rescue;
            RefreshView();
        }

        private void FinishRound()
        {
            int completedRound = State == null ? 0 : State.Round;
            _pendingRoundAdvance = false;
            ApplyTurnFlow(_rules.FinishRoundAndDrawGlobalCard(State));
            if (State != null && State.Phase != GamePhase.GameOver)
                SaveLocalCheckpoint(false, "ROUND_END",
                    "Fin Ronda " + completedRound.ToString(CultureInfo.InvariantCulture));
        }

        private void FinishRoundPreservingNotices(IEnumerable<RuleMessage> additionalMessages)
        {
            var retained = additionalMessages == null
                ? new List<RuleMessage>()
                : new List<RuleMessage>(additionalMessages);
            FinishRound();
            if (retained.Count == 0) return;

            _statusAdditionalMessages = retained;
            RefreshView();
        }

        private void AcknowledgeGlobalCard()
        {
            ApplyTurnFlow(_rules.AcknowledgeGlobalCard(State));
        }

        private void ApplyTurnFlow(TurnFlowResult result)
        {
            if (result == null || !result.Success)
            {
                SetStatus(result == null ? "No se recibió un resultado de turno." : result.Message);
                RefreshView();
                return;
            }

            State = result.State;
            if (State.Phase == GamePhase.SpeculatorTurn && State.PendingDetentionRescue)
                _pendingRoundAdvance = true;
            SetStructuredStatus(result.Message, result.MessageKey,
                result.MessageArguments, result.AdditionalMessages);
            if (State.Phase == GamePhase.GameOver)
                SaveLocalCheckpoint(false, "GAME_OVER", State.Result == GameResult.Victory
                    ? "Victoria Comunitaria"
                    : "Cierre de Ronda 20");
            _pendingChoice = PendingChoice.None;

            switch (result.Stage)
            {
                case TurnFlowStage.AwaitingResourceDecision:
                    _pendingChoice = PendingChoice.Resource;
                    break;
                case TurnFlowStage.AwaitingSituationCard:
                    _pendingChoice = PendingChoice.Situation;
                    break;
                case TurnFlowStage.AwaitingBureaucracyDecision:
                    _pendingChoice = PendingChoice.Bureaucracy;
                    break;
                case TurnFlowStage.AwaitingCrowdfundingDecision:
                    _pendingChoice = PendingChoice.Crowdfunding;
                    break;
                case TurnFlowStage.AwaitingTragedyVote:
                    _pendingChoice = PendingChoice.Tragedy;
                    _tragedySelection.Clear();
                    break;
                case TurnFlowStage.AwaitingAgoraCouncil:
                    _pendingChoice = PendingChoice.AgoraVote;
                    break;
                case TurnFlowStage.AwaitingDetentionRescue:
                    _pendingChoice = PendingChoice.Rescue;
                    break;
                case TurnFlowStage.RoundTransition:
                    FinishRoundPreservingNotices(result.AdditionalMessages);
                    return;
            }

            RefreshView();
        }

        private System.Tuple<string, string> FindAffordableRescue()
        {
            if (State == null) return null;
            foreach (var victim in State.Players.Where(p => p.IsDetained))
            {
                foreach (var rescuer in State.Players.Where(p => p.Id != victim.Id))
                {
                    var cost = ReputationRules.GetEffectiveBailCostPerRound(victim, rescuer, State.Ruleset)
                                * victim.DetentionRoundsLeft;
                    if (rescuer.Wellness > cost)
                        return System.Tuple.Create(rescuer.Id, victim.Id);
                }
            }
            return null;
        }

        [Serializable]
        public sealed class NetworkRescuePayload
        {
            public string rescuerId;
            public string victimId;
        }

        [Serializable]
        public sealed class NetworkCrowdfundingPayload
        {
            public string targetPlayerId;
            public int amount;
        }

        /// <summary>
        /// Applies a validated guest intent through the same game rules used by the local UI.
        /// Returns false for unsupported or out-of-phase intents; callers must not acknowledge
        /// an intent as successfully applied when this method returns false.
        /// </summary>
        public void UiSetNetworkBridge(CommonspolyNetworkGameBridge bridge)
        {
            _networkBridge = bridge;
            if (bridge == null)
            {
                _networkActionPending = false;
                _pendingNetworkActionId = null;
            }
        }

        public void UiReceiveNetworkActionResult(NetworkActionResult result)
        {
            if (!_onlineReplica || result == null ||
                string.IsNullOrWhiteSpace(_pendingNetworkActionId) ||
                result.ActionId != _pendingNetworkActionId)
                return;

            if (result.Status == NetworkActionResultStatus.Accepted)
            {
                SetStatus(_networkActionPending
                    ? "El anfitrión aceptó la acción. Sincronizando el tablero…"
                    : "El anfitrión confirmó la acción.");
            }
            else if (result.Status == NetworkActionResultStatus.Rejected)
            {
                _networkActionPending = false;
                _pendingNetworkActionId = null;
                SetStatus("El anfitrión rechazó la acción: " +
                    (result.Code ?? "ACTION_REJECTED"));
            }
            else if (result.Status == NetworkActionResultStatus.Failed)
            {
                // The action may still be processed by the host. Keep the input
                // locked until its authoritative snapshot arrives to avoid a
                // blind retry that could duplicate the turn action.
                SetStatus("No se pudo verificar el recibo (" +
                    (result.Code ?? "RECEIPT_CHANNEL_FAILED") +
                    "). Esperando sincronización del tablero…");
            }
            else
            {
                return;
            }

            RefreshView();
        }

        private bool TryQueueReplicaAction(NetworkActionKind kind, string payloadText)
        {
            if (!_onlineReplica) return false;

            if (_networkActionPending)
            {
                SetStatus("La acción anterior sigue pendiente de confirmación del anfitrión.");
                RefreshView();
                return true;
            }

            if (_networkBridge == null)
            {
                SetStatus("No está conectado el puente de red de esta partida.");
                RefreshView();
                return true;
            }

            _pendingNetworkActionId = null;
            string actionId;
            string rejection;
            if (!_networkBridge.TrySendGuestAction(kind, payloadText, out actionId, out rejection))
                SetStatus("No se pudo enviar la acción: " + (rejection ?? "ERROR_DE_RED"));
            else
            {
                _networkActionPending = true;
                _pendingNetworkActionId = actionId;
                SetStatus("Acción enviada al anfitrión. Esperando confirmación…");
            }

            RefreshView();
            return true;
        }

        public void UiSetNetworkReplica(bool isReplica)
        {
            if (_onlineReplica == isReplica) return;
            _onlineReplica = isReplica;
            if (!_onlineReplica)
            {
                _networkActionPending = false;
                _pendingNetworkActionId = null;
            }
            if (_onlineReplica)
                SetStatus("Partida online sincronizada con el anfitrión.");
            RefreshView();
        }

        public bool UiApplyNetworkSnapshot(
            NetworkRoomDescriptor room,
            NetworkGameSnapshot snapshot,
            out string rejection,
            out IList<string> warnings)
        {
            GameState replicaBase = State;
            if (!HasSnapshotCharacterRoster(replicaBase, snapshot))
            {
                replicaBase = CreateSnapshotCompatibleBase(room, snapshot, out rejection);
                if (replicaBase == null)
                {
                    warnings = new List<string>();
                    return false;
                }
            }

            GameState next;
            if (!CommonspolySnapshotApplier.TryApply(replicaBase, room, snapshot,
                out next, out rejection, out warnings))
                return false;

            State = next;
            _networkActionPending = false;
            // Keep the action ID briefly so a delayed Firestore receipt can still
            // display the host's decision when its snapshot arrived first.
            _tragedySelection.Clear();
            _pendingChoice = PendingChoice.None;

            if (State.PendingAgoraVote)
                _pendingChoice = PendingChoice.AgoraVote;
            else if (State.PendingDetentionRescue)
                _pendingChoice = PendingChoice.Rescue;
            else
            {
                switch (snapshot.ActiveModal)
                {
                    case "SITUATION_CARD": _pendingChoice = PendingChoice.Situation; break;
                    case "TRAGEDY_VOTE": _pendingChoice = PendingChoice.Tragedy; break;
                    case "BUREAUCRACY": _pendingChoice = PendingChoice.Bureaucracy; break;
                    case "CROWDFUNDING": _pendingChoice = PendingChoice.Crowdfunding; break;
                    case "NEIGHBORHOOD_DECISION": _pendingChoice = PendingChoice.NeighborhoodVote; break;
                }

                if (_pendingChoice == PendingChoice.None &&
                    State.Phase == GamePhase.TileActionDecision &&
                    !string.IsNullOrEmpty(State.CurrentSituationCardId))
                    _pendingChoice = PendingChoice.Situation;

                if (_pendingChoice == PendingChoice.None && State.Phase == GamePhase.TileActionDecision)
                {
                    var activeTile = State.Tiles.FirstOrDefault(t => t.Id == State.ActivePlayer.Position);
                    if (activeTile != null &&
                        (activeTile.Category == TileCategory.Resource || activeTile.Category == TileCategory.AgoraEntry))
                        _pendingChoice = PendingChoice.Resource;
                    else if (State.NeighborhoodDecision != null && State.ActivePlayer != null &&
                        NeighborhoodDecisionRules.IsAtPollingStation(State, State.ActivePlayer) &&
                        !State.NeighborhoodDecision.VotesCast.Contains(State.ActivePlayer.Id))
                        _pendingChoice = PendingChoice.NeighborhoodVote;
                }
            }

            SetStatus(warnings != null && warnings.Count > 0
                ? "Estado online actualizado; hay datos extendidos que el protocolo actual no transmite."
                : "Estado online actualizado desde el anfitrión (versión " + snapshot.StateVersion + ").");
            RefreshView();
            return true;
        }

        private static bool HasSnapshotCharacterRoster(GameState state, NetworkGameSnapshot snapshot)
        {
            if (state == null || state.Players == null || snapshot == null || snapshot.Players == null ||
                state.Players.Count != snapshot.Players.Count)
                return false;

            var ids = new HashSet<string>(state.Players.Where(p => p != null).Select(p => p.Id));
            return ids.Count == state.Players.Count &&
                   snapshot.Players.All(p => p != null && ids.Contains(p.Id));
        }

        private GameState CreateSnapshotCompatibleBase(
            NetworkRoomDescriptor room,
            NetworkGameSnapshot snapshot,
            out string rejection)
        {
            rejection = null;
            if (room == null || snapshot == null || snapshot.Players == null ||
                snapshot.Players.Count < 2 || snapshot.Players.Count > 8 ||
                snapshot.Speculators == null || snapshot.Speculators.Count > 3)
            {
                rejection = "INVALID_REPLICA_SETUP_ROSTER";
                return null;
            }

            var selectedIds = snapshot.Players.Select(p => p == null ? null : p.Id).ToList();
            if (selectedIds.Any(string.IsNullOrWhiteSpace) ||
                selectedIds.Distinct().Count() != selectedIds.Count)
            {
                rejection = "INVALID_REPLICA_CHARACTER_IDS";
                return null;
            }

            var replicaDifficulty = difficulty;
            if (!string.IsNullOrWhiteSpace(room.Difficulty))
            {
                switch (room.Difficulty)
                {
                    case "MAD_MAX": replicaDifficulty = DifficultyLevel.MadMax; break;
                    case "EN_TRANSICION": replicaDifficulty = DifficultyLevel.InTransition; break;
                    case "COMUNLANDIA": replicaDifficulty = DifficultyLevel.Comunlandia; break;
                    default:
                        rejection = "UNKNOWN_ROOM_DIFFICULTY";
                        return null;
                }
            }

            RulesetMode replicaRuleset;
            if (room.RulesetMode == "OFFICIAL") replicaRuleset = RulesetMode.Official;
            else if (room.RulesetMode == "EXPANDED") replicaRuleset = RulesetMode.Expanded;
            else
            {
                rejection = "UNKNOWN_ROOM_RULESET";
                return null;
            }

            try
            {
                return _rules.CreateNewGame(new NewGameConfig
                {
                    Seed = randomSeed,
                    Mode = GameMode.OnlineMultiplayer,
                    Difficulty = replicaDifficulty,
                    Ruleset = replicaRuleset,
                    PlayerCount = selectedIds.Count,
                    HumanPlayerCount = selectedIds.Count,
                    SpeculatorCount = snapshot.Speculators.Count,
                    SelectedCharacterIds = selectedIds
                });
            }
            catch (Exception exception)
            {
                rejection = "REPLICA_BASE_CREATION_FAILED: " + exception.Message;
                return null;
            }
        }

        public bool UiApplyNetworkAction(NetworkRoomAction action, out string rejection)
        {
            rejection = null;
            if (State == null || action == null)
                return RejectNetworkAction("GAME_STATE_MISSING", out rejection);
            if (State.Phase == GamePhase.GameOver)
                return RejectNetworkAction("GAME_ALREADY_FINISHED", out rejection);

            switch (action.Kind)
            {
                case NetworkActionKind.RollDice:
                    if (!IsHumanTurnReady) return RejectNetworkAction("TURN_NOT_READY", out rejection);
                    RollActivePlayer();
                    return true;

                case NetworkActionKind.UnlockTile:
                    if (_pendingChoice != PendingChoice.Resource) return RejectNetworkAction("RESOURCE_DECISION_NOT_PENDING", out rejection);
                    return ApplyNetworkTurnFlow(_rules.ResolveResourceDecision(State, true), out rejection);

                case NetworkActionKind.PassTile:
                    if (_pendingChoice != PendingChoice.Resource) return RejectNetworkAction("RESOURCE_DECISION_NOT_PENDING", out rejection);
                    return ApplyNetworkTurnFlow(_rules.ResolveResourceDecision(State, false), out rejection);

                case NetworkActionKind.TryAgora:
                    if (!IsHumanTurnReady) return RejectNetworkAction("TURN_NOT_READY", out rejection);
                    return ApplyNetworkAgoraResult(AgoraRules.TryEnterAgora(State), out rejection);

                case NetworkActionKind.StayAgora:
                    if (!IsHumanTurnReady || State.ActivePlayer == null || !State.ActivePlayer.InAgora)
                        return RejectNetworkAction("ACTIVE_PLAYER_NOT_IN_AGORA", out rejection);
                    return ApplyNetworkTurnFlow(_rules.StayInAgora(State), out rejection);

                case NetworkActionKind.ResolveCard:
                    if (_pendingChoice != PendingChoice.Situation)
                        return RejectNetworkAction("SITUATION_CARD_NOT_PENDING", out rejection);
                    return ApplyNetworkTurnFlow(_rules.ResolveSituationCard(State), out rejection);

                case NetworkActionKind.AckGlobalCard:
                    if (State.Phase != GamePhase.GlobalCard)
                        return RejectNetworkAction("GLOBAL_CARD_NOT_PENDING", out rejection);
                    return ApplyNetworkTurnFlow(_rules.AcknowledgeGlobalCard(State), out rejection);

                case NetworkActionKind.AgoraInsurrection:
                    GoodType category;
                    if (!TryParseGoodType(action.PayloadText, out category))
                        return RejectNetworkAction("INVALID_AGORA_CATEGORY", out rejection);
                    if (!State.PendingAgoraVote || State.Phase != GamePhase.AgoraCouncil)
                        return RejectNetworkAction("AGORA_VOTE_NOT_PENDING", out rejection);
                    return ApplyNetworkAgoraResult(AgoraRules.ExecuteInsurrection(State, category), out rejection);

                case NetworkActionKind.OpenDetentionRescue:
                    if (!State.PendingDetentionRescue)
                        return RejectNetworkAction("DETENTION_RESCUE_NOT_PENDING", out rejection);
                    _pendingChoice = PendingChoice.Rescue;
                    RefreshView();
                    return true;

                case NetworkActionKind.DetentionRescue:
                case NetworkActionKind.RescuePlayer:
                    NetworkRescuePayload rescue;
                    if (!TryReadJson(action.PayloadText, out rescue) ||
                        string.IsNullOrWhiteSpace(rescue.rescuerId) ||
                        string.IsNullOrWhiteSpace(rescue.victimId) ||
                        _pendingChoice != PendingChoice.Rescue ||
                        !State.Players.Any(p => p.Id == rescue.rescuerId) ||
                        !State.Players.Any(p => p.Id == rescue.victimId && p.IsDetained))
                        return RejectNetworkAction("INVALID_DETENTION_RESCUE", out rejection);
                    return ApplyNetworkTurnFlow(_rules.ResolveDetentionRescue(State, rescue.rescuerId, rescue.victimId), out rejection);

                case NetworkActionKind.TragedySelect:
                    if (_pendingChoice != PendingChoice.Tragedy)
                        return RejectNetworkAction("TRAGEDY_NOT_PENDING", out rejection);
                    List<int> tileIds;
                    if (!TryParseTileIdArray(action.PayloadText, out tileIds) ||
                        tileIds.Count != TragedySelectionRequiredCount || tileIds.Count == 0)
                        return RejectNetworkAction("INVALID_TRAGEDY_SELECTION", out rejection);
                    var eligibleTiles = new HashSet<int>(State.Tiles
                        .Where(t => t.State == GoodState.Common && t.Category != TileCategory.InalienableCommon)
                        .Select(t => t.Id));
                    if (tileIds.Any(id => !eligibleTiles.Contains(id)))
                        return RejectNetworkAction("INELIGIBLE_TRAGEDY_TILE", out rejection);
                    var tragedyResult = _rules.ResolveTragedyVote(State, tileIds);
                    if (tragedyResult == null || !tragedyResult.Success || tragedyResult.State == null)
                        return RejectNetworkAction(tragedyResult == null ? "TRAGEDY_RESULT_MISSING" :
                            (string.IsNullOrEmpty(tragedyResult.ErrorCode) ? "TRAGEDY_REJECTED" : tragedyResult.ErrorCode), out rejection);
                    _tragedySelection.Clear();
                    return ApplyNetworkTurnFlow(tragedyResult, out rejection);

                case NetworkActionKind.BureaucracyTransform:
                    int bureaucracyTileId;
                    if (_pendingChoice != PendingChoice.Bureaucracy ||
                        !int.TryParse(action.PayloadText, NumberStyles.Integer, CultureInfo.InvariantCulture, out bureaucracyTileId) ||
                        bureaucracyTileId < 0 || bureaucracyTileId >= 40)
                        return RejectNetworkAction("INVALID_BUREAUCRACY_TARGET", out rejection);
                    return ApplyNetworkTurnFlow(_rules.ResolveBureaucracy(State, bureaucracyTileId), out rejection);

                case NetworkActionKind.CrowdfundDonate:
                    NetworkCrowdfundingPayload donation;
                    if (_pendingChoice != PendingChoice.Crowdfunding ||
                        !TryReadJson(action.PayloadText, out donation) ||
                        string.IsNullOrWhiteSpace(donation.targetPlayerId) ||
                        donation.amount < 1 || donation.amount > 3 ||
                        !State.Players.Any(p => p.Id == donation.targetPlayerId))
                        return RejectNetworkAction("INVALID_CROWDFUNDING_DONATION", out rejection);
                    return ApplyNetworkTurnFlow(_rules.ResolveCrowdfunding(State, donation.targetPlayerId, donation.amount), out rejection);

                case NetworkActionKind.OpenNeighborhoodDecision:
                    if (!IsHumanTurnReady || State.Ruleset != RulesetMode.Expanded || State.NeighborhoodDecision != null)
                        return RejectNetworkAction("NEIGHBORHOOD_DECISION_NOT_AVAILABLE", out rejection);
                    TriggerNeighborhoodDecision();
                    return true;

                case NetworkActionKind.NeighborhoodVote:
                    if (State.NeighborhoodDecision == null || State.ActivePlayer == null ||
                        !NeighborhoodDecisionRules.IsAtPollingStation(State, State.ActivePlayer) ||
                        State.NeighborhoodDecision.VotesCast == null ||
                        State.NeighborhoodDecision.VotesCast.Contains(State.ActivePlayer.Id))
                        return RejectNetworkAction("NEIGHBORHOOD_VOTE_NOT_AVAILABLE", out rejection);
                    return ApplyNetworkNeighborhoodVote(out rejection);

                case NetworkActionKind.CloseModal:
                    if (_pendingChoice != PendingChoice.Bureaucracy && _pendingChoice != PendingChoice.Crowdfunding)
                        return RejectNetworkAction("NO_DISMISSIBLE_DECISION", out rejection);
                    UiPassOptionalDecision();
                    return true;

                case NetworkActionKind.SkipDetentionRescue:
                    if (_pendingChoice != PendingChoice.Rescue)
                        return RejectNetworkAction("DETENTION_RESCUE_NOT_PENDING", out rejection);
                    return ApplyNetworkTurnFlow(_rules.SkipDetentionRescue(State), out rejection);

                case NetworkActionKind.Chat:
                case NetworkActionKind.ReclaimSeat:
                    return RejectNetworkAction("ACTION_HANDLED_BY_NETWORK_BRIDGE", out rejection);

                default:
                    return RejectNetworkAction("UNSUPPORTED_NETWORK_ACTION", out rejection);
            }
        }

        public bool UiSetPlayerControllerById(string playerId, ControllerType controller)
        {
            if (State == null || string.IsNullOrWhiteSpace(playerId)) return false;
            var player = State.Players.FirstOrDefault(p => p.Id == playerId);
            if (player == null) return false;
            if (player.Controller == controller) return true;

            var next = State.DeepClone();
            next.Players.First(p => p.Id == playerId).Controller = controller;
            State = next;
            SetStatus(player.Name + " vuelve a estar controlada por " + controller + ".");
            RefreshView();
            return true;
        }

        private bool ApplyNetworkTurnFlow(TurnFlowResult result, out string rejection)
        {
            rejection = null;
            if (result == null || !result.Success || result.State == null)
            {
                rejection = result == null ? "TURN_RESULT_MISSING" :
                    (string.IsNullOrEmpty(result.ErrorCode) ? "TURN_ACTION_REJECTED" : result.ErrorCode);
                if (result != null && !string.IsNullOrEmpty(result.Message))
                    SetStatus(result.Message);
                RefreshView();
                return false;
            }

            ApplyTurnFlow(result);
            return true;
        }

        private bool ApplyNetworkNeighborhoodVote(out string rejection)
        {
            rejection = null;
            var phaseBeforeVote = State.Phase;
            var vote = NeighborhoodDecisionRules.CastCurrentPlayerVote(State);
            if (vote == null || !vote.Success || vote.State == null)
            {
                rejection = vote == null ? "NEIGHBORHOOD_VOTE_RESULT_MISSING" :
                    (string.IsNullOrEmpty(vote.ErrorCode) ? "NEIGHBORHOOD_VOTE_REJECTED" : vote.ErrorCode);
                if (vote != null && !string.IsNullOrEmpty(vote.Message))
                    SetStructuredStatus(vote.Message, vote.MessageKey, vote.MessageArguments);
                RefreshView();
                return false;
            }

            State = vote.State;
            SetStructuredStatus(vote.Message, vote.MessageKey, vote.MessageArguments);
            _pendingChoice = PendingChoice.None;
            if (State.Phase == GamePhase.GameOver)
                RefreshView();
            else if (phaseBeforeVote == GamePhase.TileActionDecision)
                ResolveLanding();
            else
                RefreshView();
            return true;
        }

        private bool ApplyNetworkAgoraResult(RuleResult result, out string rejection)
        {
            rejection = null;
            if (result == null || !result.Success || result.State == null)
            {
                rejection = result == null ? "AGORA_RULE_RESULT_MISSING" :
                    (string.IsNullOrEmpty(result.ErrorCode) ? "AGORA_ACTION_REJECTED" : result.ErrorCode);
                if (result != null && !string.IsNullOrEmpty(result.Message))
                    SetStatus(result.Message);
                RefreshView();
                return false;
            }

            State = result.State;
            SetStatus(result.Message);
            _pendingChoice = State.PendingAgoraVote ? PendingChoice.AgoraVote : PendingChoice.None;
            RefreshView();
            return true;
        }

        private static bool TryParseGoodType(string value, out GoodType category)
        {
            switch (value)
            {
                case "HEALTH": category = GoodType.Health; return true;
                case "URBAN": category = GoodType.Urban; return true;
                case "KNOWLEDGE": category = GoodType.Knowledge; return true;
                case "ENVIRONMENT": category = GoodType.Environment; return true;
                default: category = GoodType.Health; return false;
            }
        }

        private static bool TryReadJson<T>(string json, out T value) where T : class
        {
            value = null;
            if (string.IsNullOrWhiteSpace(json)) return false;
            try
            {
                value = JsonUtility.FromJson<T>(json);
                return value != null;
            }
            catch
            {
                return false;
            }
        }

        private static bool TryParseTileIdArray(string json, out List<int> tileIds)
        {
            tileIds = new List<int>();
            if (string.IsNullOrWhiteSpace(json)) return false;
            var trimmed = json.Trim();
            if (trimmed.Length < 2 || trimmed[0] != '[' || trimmed[trimmed.Length - 1] != ']')
                return false;
            var inner = trimmed.Substring(1, trimmed.Length - 2).Trim();
            if (inner.Length == 0) return true;

            var seen = new HashSet<int>();
            var parts = inner.Split(',');
            for (int i = 0; i < parts.Length; i++)
            {
                int tileId;
                if (!int.TryParse(parts[i].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out tileId) ||
                    tileId < 0 || tileId >= 40 || !seen.Add(tileId))
                    return false;
                tileIds.Add(tileId);
            }
            return true;
        }

        private static bool RejectNetworkAction(string code, out string rejection)
        {
            rejection = code;
            return false;
        }

        public string PendingChoiceName => _pendingChoice.ToString();
        public string StatusMessage => _status ?? string.Empty;
        public string StatusMessageKey => _statusMessageKey;
        public string[] StatusMessageArguments => _statusMessageArguments;
        public IReadOnlyList<RuleMessage> StatusAdditionalMessages => _statusAdditionalMessages;

        private void SetStatus(string message)
        {
            _status = message ?? string.Empty;
            _statusMessageKey = null;
            _statusMessageArguments = null;
            _statusAdditionalMessages.Clear();
        }

        private void SetStructuredStatus(
            string fallbackMessage,
            string messageKey,
            string[] messageArguments,
            IEnumerable<RuleMessage> additionalMessages = null)
        {
            _status = fallbackMessage ?? string.Empty;
            _statusMessageKey = messageKey;
            _statusMessageArguments = messageArguments == null
                ? null : (string[])messageArguments.Clone();
            _statusAdditionalMessages = additionalMessages == null
                ? new List<RuleMessage>()
                : new List<RuleMessage>(additionalMessages);
        }
        public bool IsHumanTurnReady => State != null &&
            State.ActivePlayer != null &&
            State.ActivePlayer.Controller == ControllerType.Human &&
            State.Phase == GamePhase.PlayerTurnReady &&
            (!_onlineReplica || !_networkActionPending);
        public int DonationAmount => _donationAmount;
        public bool IsNetworkActionPending => _networkActionPending;
        public int TragedySelectionCount => _tragedySelection.Count;
        public int TragedySelectionRequiredCount
        {
            get
            {
                if (State == null || State.Tiles == null) return 0;
                var count = State.Tiles.Count(t =>
                    t.State == GoodState.Common && t.Category != TileCategory.InalienableCommon);
                return Mathf.Min(3, count);
            }
        }

        public bool IsTragedyTargetSelected(int tileId)
        {
            return _tragedySelection.Contains(tileId);
        }

        public void UiSetPaused(bool paused)
        {
            if (State == null || State.Phase == GamePhase.GameOver) return;
            IsPaused = paused;
            if (_networkBridge != null)
                SetStatus(paused ? "Partida pausada localmente." : "Partida reanudada.");
        }

        public void UiSetStatus(string message)
        {
            SetStatus(message ?? string.Empty);
            RefreshView();
        }

        public void UiRollActivePlayer()
        {
            if (!IsHumanTurnReady) return;
            if (TryQueueReplicaAction(NetworkActionKind.RollDice, string.Empty)) return;
            RollActivePlayer();
        }

        public void UiAcknowledgeGlobalCard()
        {
            if (State != null && State.Phase == GamePhase.GlobalCard)
            {
                if (TryQueueReplicaAction(NetworkActionKind.AckGlobalCard, string.Empty)) return;
                AcknowledgeGlobalCard();
            }
        }

        public void UiResolveNeighborhoodVote()
        {
            if (_pendingChoice == PendingChoice.NeighborhoodVote)
            {
                if (TryQueueReplicaAction(NetworkActionKind.NeighborhoodVote, string.Empty)) return;
                ResolveNeighborhoodVote();
            }
        }

        public void UiResolveResourceDecision(bool unlock)
        {
            if (_pendingChoice == PendingChoice.Resource)
            {
                if (TryQueueReplicaAction(
                    unlock ? NetworkActionKind.UnlockTile : NetworkActionKind.PassTile,
                    string.Empty)) return;
                ResolveResourceDecision(unlock);
            }
        }

        public void UiResolveSituationCard()
        {
            if (_pendingChoice == PendingChoice.Situation)
            {
                if (TryQueueReplicaAction(NetworkActionKind.ResolveCard, string.Empty)) return;
                ResolveSituationCard();
            }
        }

        public void UiResolveBureaucracy(int tileId)
        {
            if (_pendingChoice == PendingChoice.Bureaucracy)
            {
                if (TryQueueReplicaAction(NetworkActionKind.BureaucracyTransform,
                    tileId.ToString(CultureInfo.InvariantCulture))) return;
                ResolveBureaucracy(tileId);
            }
        }

        public void UiSetDonationAmount(int amount)
        {
            _donationAmount = Mathf.Clamp(amount, 1, 3);
            if (_hud != null) _hud.Render();
        }

        public void UiResolveCrowdfunding(string recipientId)
        {
            if (_pendingChoice == PendingChoice.Crowdfunding)
            {
                if (TryQueueReplicaAction(NetworkActionKind.CrowdfundDonate,
                    JsonUtility.ToJson(new NetworkCrowdfundingPayload
                    {
                        targetPlayerId = recipientId,
                        amount = _donationAmount
                    }))) return;
                ResolveCrowdfunding(recipientId, _donationAmount);
            }
        }

        public void UiToggleTragedyTarget(int tileId, bool selected)
        {
            if (_pendingChoice != PendingChoice.Tragedy) return;
            if (selected)
            {
                if (_tragedySelection.Count < TragedySelectionRequiredCount)
                    _tragedySelection.Add(tileId);
            }
            else
            {
                _tragedySelection.Remove(tileId);
            }
            if (_hud != null) _hud.Render();
        }

        public void UiConfirmTragedy()
        {
            if (_pendingChoice == PendingChoice.Tragedy &&
                _tragedySelection.Count == TragedySelectionRequiredCount)
            {
                var tileIds = _tragedySelection.OrderBy(id => id).ToList();
                if (TryQueueReplicaAction(NetworkActionKind.TragedySelect,
                    string.Join(",", tileIds))) return;
                ResolveTragedy(tileIds);
            }
        }

        public void UiResolveAgoraVote(GoodType category)
        {
            if (_pendingChoice == PendingChoice.AgoraVote)
            {
                if (TryQueueReplicaAction(NetworkActionKind.AgoraInsurrection,
                    category.ToString())) return;
                ResolveAgoraVote(category);
            }
        }

        public void UiResolveRescue(string rescuerId, string victimId)
        {
            if (_pendingChoice == PendingChoice.Rescue)
            {
                if (TryQueueReplicaAction(NetworkActionKind.DetentionRescue,
                    JsonUtility.ToJson(new NetworkRescuePayload
                    {
                        rescuerId = rescuerId,
                        victimId = victimId
                    }))) return;
                ResolveRescue(rescuerId, victimId);
            }
        }

        public void UiSkipRescue()
        {
            if (_pendingChoice == PendingChoice.Rescue)
            {
                if (TryQueueReplicaAction(NetworkActionKind.SkipDetentionRescue, string.Empty)) return;
                SkipRescue();
            }
        }

        public void UiPassOptionalDecision()
        {
            if (_pendingChoice != PendingChoice.Bureaucracy &&
                _pendingChoice != PendingChoice.Crowdfunding) return;
            if (TryQueueReplicaAction(NetworkActionKind.CloseModal, string.Empty)) return;
            _pendingChoice = PendingChoice.None;
            AdvanceTurn();
        }

        public void UiStayInAgora()
        {
            if (IsHumanTurnReady && State.ActivePlayer.InAgora)
            {
                if (TryQueueReplicaAction(NetworkActionKind.StayAgora, string.Empty)) return;
                ApplyTurnFlow(_rules.StayInAgora(State));
            }
        }

        public void UiTriggerNeighborhoodDecision()
        {
            if (IsHumanTurnReady && State.NeighborhoodDecision == null &&
                State.Ruleset == RulesetMode.Expanded)
            {
                if (TryQueueReplicaAction(NetworkActionKind.OpenNeighborhoodDecision, string.Empty)) return;
                TriggerNeighborhoodDecision();
            }
        }

        public void UiVoteAtPollingStation()
        {
            if (IsHumanTurnReady && State.NeighborhoodDecision != null &&
                NeighborhoodDecisionRules.IsAtPollingStation(State, State.ActivePlayer) &&
                !State.NeighborhoodDecision.VotesCast.Contains(State.ActivePlayer.Id))
            {
                if (TryQueueReplicaAction(NetworkActionKind.NeighborhoodVote, string.Empty)) return;
                ResolveNeighborhoodVote();
            }
        }

        private void HandleBoardTileSelected(BoardTile tile)
        {
            if (tile == null) return;
            var details = string.IsNullOrWhiteSpace(tile.Description)
                ? tile.DisplayName
                : tile.DisplayName + " — " + tile.Description;
            SetStatus(details + "  ·  Casilla " + tile.Id + " (" + tile.Category + ").");
            if (_hud != null) _hud.Render();
        }

        private void RefreshView()
        {
            if (State == null) return;
            StateChanged?.Invoke(State);
            if (_board != null)
            {
                _board.Render(State);
                PresentCurrentCardIfNeeded();
            }
            if (_hud != null)
                _hud.Render();
            SaveLocalCheckpoint();
        }

        private void PresentCurrentCardIfNeeded()
        {
            if (_board == null || State == null) return;

            if (State.Phase == GamePhase.GlobalCard &&
                !string.IsNullOrEmpty(State.CurrentGlobalCardId))
            {
                _lastPresentedSituationCardId = string.Empty;
                if (_lastPresentedGlobalCardId != State.CurrentGlobalCardId)
                {
                    var card = CardCatalog.GlobalCards.Find(
                        candidate => candidate.Id == State.CurrentGlobalCardId);
                    if (card != null)
                        _board.PlayCardReveal(
                            CommonspolyLocalization.Get("card.global.heading", "ACONTECIMIENTO GLOBAL"),
                            CommonspolyLocalization.CardText(card.Id, "title", card.Title),
                            CommonspolyLocalization.CardText(card.Id, "description", card.Description), null, true);
                    _lastPresentedGlobalCardId = State.CurrentGlobalCardId;
                }
                return;
            }

            _lastPresentedGlobalCardId = string.Empty;
            if (_pendingChoice == PendingChoice.Situation &&
                !string.IsNullOrEmpty(State.CurrentSituationCardId))
            {
                if (_lastPresentedSituationCardId != State.CurrentSituationCardId)
                {
                    var card = CardCatalog.SituationCards.Find(
                        candidate => candidate.Id == State.CurrentSituationCardId);
                    if (card != null)
                        _board.PlayCardReveal(
                            CommonspolyLocalization.Get("card.situation.heading", "SITUACIÓN"),
                            CommonspolyLocalization.CardText(card.Id, "title", card.Title),
                            CommonspolyLocalization.CardText(card.Id, "description", card.Description),
                            CommonspolyLocalization.CardText(card.Id, "impact", card.ImpactText), false);
                    _lastPresentedSituationCardId = State.CurrentSituationCardId;
                }
                return;
            }

            _lastPresentedSituationCardId = string.Empty;
        }

        private void OnGUI()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            DrawOnlineReceiptDiagnostic();
#endif
            if (_hud != null && _hud.IsAvailable) return;
            if (State == null) return;

            DrawTopStatusBar();

            if (State.Phase == GamePhase.GameOver)
            {
                DrawGameOverPanel();
                return;
            }

            DrawCommunityPanel();
            DrawActionPanel();
            DrawCameraHint();
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>
        /// True only for a synchronized online guest whose own human turn is ready
        /// and whose active character is not in the Agora. The resulting StayAgora
        /// intent is transport-valid but must be rejected by the authoritative host.
        /// </summary>
        public bool UiCanSendDiagnosticAgoraRejection =>
            _onlineReplica &&
            IsHumanTurnReady &&
            State != null &&
            State.ActivePlayer != null &&
            !State.ActivePlayer.InAgora;

        /// <summary>Queues a deliberately invalid, non-mutating online test intent.</summary>
        public void UiSendDiagnosticAgoraRejection()
        {
            if (!UiCanSendDiagnosticAgoraRejection)
            {
                SetStatus("La prueba requiere turno propio sincronizado y personaje fuera del Ágora.");
                RefreshView();
                return;
            }

            // Reuse the normal guest-action path so pending locks and receipt matching
            // behave exactly as they do for real player actions.
            TryQueueReplicaAction(NetworkActionKind.StayAgora, string.Empty);
        }

        private void DrawOnlineReceiptDiagnostic()
        {
            if (!_onlineReplica || State == null) return;

            const float panelWidth = 380f;
            const float panelHeight = 142f;
            float left = Mathf.Max(12f, Screen.width - panelWidth - 12f);
            float top = Mathf.Max(12f, Screen.height - panelHeight - 12f);
            GUILayout.BeginArea(new Rect(left, top, panelWidth, panelHeight), GUI.skin.box);
            GUILayout.Label("DIAGNÓSTICO ONLINE · SOLO EDITOR / DEVELOPMENT BUILD");
            GUILayout.Label("Invitado · turno propio · personaje fuera del Ágora");
            GUILayout.Label(StatusMessage, GUILayout.Height(34f));

            bool previousEnabled = GUI.enabled;
            GUI.enabled = UiCanSendDiagnosticAgoraRejection;
            if (GUILayout.Button("ENVIAR RECHAZO CONTROLADO", GUILayout.Height(32f)))
                UiSendDiagnosticAgoraRejection();
            GUI.enabled = previousEnabled;
            GUILayout.EndArea();
        }
#endif

        private void DrawTopStatusBar()
        {
            var width = Screen.width - 28f;
            GUILayout.BeginArea(new Rect(14f, 12f, width, 72f), GUI.skin.box);
            GUILayout.BeginHorizontal();

            GUILayout.BeginVertical(GUILayout.Width(250f));
            GUILayout.Label("COMMONSPOLY", TitleStyle());
            GUILayout.Label("JUEGO COOPERATIVO · PROTOTIPO UNITY", SmallStyle());
            GUILayout.EndVertical();

            GUILayout.Space(12f);
            DrawTopMetric("RONDA", State.Round + " / 20", 92f);
            DrawTopMetric("MODO", State.Mode.ToString(), 108f);
            DrawTopMetric("DIFICULTAD", State.Difficulty.ToString(), 142f);
            DrawTopMetric("REGLAS", State.Ruleset.ToString(), 108f);

            GUILayout.FlexibleSpace();
            if (State.ActivePlayer != null)
            {
                GUILayout.BeginVertical(GUILayout.Width(190f));
                GUILayout.Label("TURNO ACTUAL", SmallStyle());
                GUILayout.Label(State.ActivePlayer.Name, MetricValueStyle());
                GUILayout.EndVertical();
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            var atmosphere = GetAtmosphereSummary();
            GUILayout.Label(atmosphere, SmallStyle(), GUILayout.ExpandWidth(true));
            GUILayout.Label("FASE: " + GetPhaseLabel(), SmallStyle(), GUILayout.Width(180f));
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void DrawTopMetric(string label, string value, float width)
        {
            GUILayout.BeginVertical(GUILayout.Width(width));
            GUILayout.Label(label, SmallStyle());
            GUILayout.Label(value, MetricValueStyle());
            GUILayout.EndVertical();
        }

        private string GetAtmosphereSummary()
        {
            if (State.ActiveCrisis != null)
                return CommonspolyLocalization.Format(
                    "hud.atmosphere.crisis", "CRISIS · {0} · {1} turnos",
                    CommonspolyEnvironmentalText.CrisisTitle(State.ActiveCrisis),
                    State.ActiveCrisis.TurnsRemaining);

            if (State.ActiveWeatherEvent != null)
                return CommonspolyLocalization.Format(
                    "hud.atmosphere.event", "CLIMA · {0} · {1} turnos",
                    CommonspolyEnvironmentalText.WeatherTitle(State.ActiveWeatherEvent),
                    State.ActiveWeatherEvent.TurnsRemaining);

            var weather = WeatherRules.ResolveWeather(State);
            return CommonspolyLocalization.Format(
                "hud.atmosphere.current", "CLIMA · {0} · intensidad {1}",
                CommonspolyEnvironmentalText.WeatherConditionTitle(weather.Type),
                weather.Intensity.ToString("0.00", CommonspolyLocalization.CultureInfoForCurrentLocale()));
        }

        private string GetPhaseLabel()
        {
            switch (State.Phase)
            {
                case GamePhase.PlayerTurnReady: return "Turno de participante";
                case GamePhase.TileActionDecision: return "Decisión de casilla";
                case GamePhase.GlobalCard: return "Carta global";
                case GamePhase.RoundTransition: return "Cierre de ronda";
                case GamePhase.GameOver: return "Partida finalizada";
                default: return State.Phase.ToString();
            }
        }

        private void DrawCommunityPanel()
        {
            var panelWidth = Mathf.Clamp(Screen.width * 0.25f, 300f, 370f);
            var panelHeight = Mathf.Max(190f, Screen.height - 124f);
            GUILayout.BeginArea(new Rect(14f, 94f, panelWidth, panelHeight), GUI.skin.box);
            _scroll = GUILayout.BeginScrollView(_scroll);

            GUILayout.Label("PERSONA ACTIVA", SectionStyle());
            var active = State.ActivePlayer;
            if (active != null)
            {
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.Label(active.Name + " · " + active.Controller, MetricValueStyle());
                GUILayout.Label("Posición " + active.Position +
                                (active.InAgora ? " · Ágora" : string.Empty) +
                                (active.IsDetained ? " · Detenida (" + active.DetentionRoundsLeft + ")" : string.Empty),
                                WordWrapStyle());
                GUILayout.BeginHorizontal();
                DrawCompactMetric("BIENESTAR", active.Wellness.ToString());
                DrawCompactMetric("LEGITIMIDAD", active.Legitimacy.ToString());
                DrawCompactMetric("REPUTACIÓN", active.NeighborhoodReputation.ToString());
                GUILayout.EndHorizontal();
                GUILayout.Label("Cuidados " + active.Care + " · Ocupación " + active.Occupy +
                                " · Compartir " + active.Share + " · Regeneración " + active.Regenerate,
                                SmallStyle());
                GUILayout.EndVertical();
            }

            GUILayout.Space(8f);
            GUILayout.Label("COMUNIDAD", SectionStyle());
            foreach (var participant in State.Players)
            {
                var isActive = active != null && participant.Id == active.Id;
                var stateLabel = participant.InAgora ? "ÁGORA" :
                    participant.IsDetained ? "DETENIDA " + participant.DetentionRoundsLeft : "EN TABLERO";
                GUILayout.BeginHorizontal(GUI.skin.box);
                GUILayout.BeginVertical(GUILayout.ExpandWidth(true));
                GUILayout.Label((isActive ? "▶ " : string.Empty) + participant.Name,
                    isActive ? MetricValueStyle() : WordWrapStyle());
                GUILayout.Label(stateLabel, SmallStyle());
                GUILayout.EndVertical();
                GUILayout.Label("B " + participant.Wellness + "\nL " + participant.Legitimacy +
                                "\nR " + participant.NeighborhoodReputation,
                                SmallStyle(), GUILayout.Width(78f));
                GUILayout.EndHorizontal();
            }

            var resources = State.Tiles.Where(t =>
                t.Category == TileCategory.Resource || t.Category == TileCategory.AgoraEntry).ToList();
            var privateCount = resources.Count(t => t.State == GoodState.Private);
            var publicCount = resources.Count(t => t.State == GoodState.Public);
            var commonCount = resources.Count(t => t.State == GoodState.Common);
            var total = resources.Count;
            var communalProgress = total == 0 ? 1f : (float)commonCount / total;

            GUILayout.Space(8f);
            GUILayout.Label("BIENES Y COMUNALIZACIÓN", SectionStyle());
            GUILayout.Label("Privados " + privateCount + "   ·   Públicos " + publicCount +
                            "   ·   Comunes " + commonCount, WordWrapStyle());
            DrawProgressBar(communalProgress, "Comunalización " + (communalProgress * 100f).ToString("0") + "%");

            var totalLegitimacy = State.Players.Sum(p => p.Legitimacy);
            var legitimacyTarget = Mathf.Max(1, State.Players.Count * 10);
            DrawProgressBar(Mathf.Clamp01((float)totalLegitimacy / legitimacyTarget),
                "Legitimidad colectiva " + totalLegitimacy + " / " + legitimacyTarget);

            if (State.Speculators != null && State.Speculators.Count > 0)
            {
                GUILayout.Space(8f);
                GUILayout.Label("ESPECULADORES", SectionStyle());
                foreach (var speculator in State.Speculators)
                    GUILayout.Label(speculator.Name + " · casilla " + speculator.Position, WordWrapStyle());
            }

            if (State.NeighborhoodDecision != null)
            {
                GUILayout.Space(8f);
                GUILayout.Label(State.NeighborhoodDecision.Title, SectionStyle());
                DrawProgressBar(
                    Mathf.Clamp01((float)(State.NeighborhoodDecision.TrustAccumulated /
                        System.Math.Max(0.01, State.NeighborhoodDecision.RequiredTrust))),
                    "Quórum " + State.NeighborhoodDecision.TrustAccumulated.ToString("0.00") +
                    " / " + State.NeighborhoodDecision.RequiredTrust.ToString("0.0"));
                GUILayout.Label("Votos emitidos: " + State.NeighborhoodDecision.VotesCast.Count,
                    SmallStyle());
            }

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void DrawCompactMetric(string label, string value)
        {
            GUILayout.BeginVertical(GUILayout.ExpandWidth(true));
            GUILayout.Label(label, SmallStyle());
            GUILayout.Label(value, MetricValueStyle());
            GUILayout.EndVertical();
        }

        private void DrawProgressBar(float value, string label)
        {
            GUILayout.Label(label, SmallStyle());
            var rect = GUILayoutUtility.GetRect(100f, 15f, GUILayout.ExpandWidth(true));
            GUI.Box(rect, GUIContent.none);
            var fill = new Rect(rect.x + 2f, rect.y + 2f,
                Mathf.Max(0f, (rect.width - 4f) * Mathf.Clamp01(value)), rect.height - 4f);
            var previousColor = GUI.color;
            GUI.color = new Color(0.20f, 0.78f, 0.62f, 1f);
            GUI.DrawTexture(fill, Texture2D.whiteTexture);
            GUI.color = previousColor;
        }

        private void DrawActionPanel()
        {
            var panelWidth = Mathf.Clamp(Screen.width * 0.27f, 320f, 410f);
            var panelHeight = Mathf.Max(190f, Screen.height - 124f);
            GUILayout.BeginArea(new Rect(Screen.width - panelWidth - 14f, 94f,
                panelWidth, panelHeight), GUI.skin.box);
            _actionScroll = GUILayout.BeginScrollView(_actionScroll);

            GUILayout.Label("CENTRO DE DECISIONES", SectionStyle());
            GUILayout.Label(GetDecisionHeading(), TitleStyle());
            GUILayout.Label(_status, WordWrapStyle());
            GUILayout.Space(8f);

            if (State.Phase == GamePhase.GlobalCard)
            {
                var card = CardCatalog.GlobalCards.Find(c => c.Id == State.CurrentGlobalCardId);
                if (card != null)
                {
                    DrawCardPanel("CARTA GLOBAL", card.Title, card.Description, null);
                }
                if (GUILayout.Button("Aplicar carta global", PrimaryButtonStyle()))
                    AcknowledgeGlobalCard();
            }
            else if (_pendingChoice == PendingChoice.NeighborhoodVote)
            {
                DrawDecisionDescription("CONSULTA VECINAL",
                    "Tu reputación determina el peso y la confianza de este voto.");
                if (GUILayout.Button("Emitir voto vecinal", PrimaryButtonStyle()))
                    ResolveNeighborhoodVote();
            }
            else if (_pendingChoice == PendingChoice.Resource)
            {
                DrawDecisionDescription("DECISIÓN SOBRE EL BIEN",
                    "Elegí si avanzar con la desprivatización y comunalización del recurso.");
                if (GUILayout.Button("Desprivatizar / comunalizar", PrimaryButtonStyle()))
                    ResolveResourceDecision(true);
                if (GUILayout.Button("Pasar", SecondaryButtonStyle()))
                    ResolveResourceDecision(false);
            }
            else if (_pendingChoice == PendingChoice.Situation)
            {
                var card = CardCatalog.SituationCards.Find(c => c.Id == State.CurrentSituationCardId);
                if (card != null)
                    DrawCardPanel("SITUACIÓN", card.Title, card.Description, card.ImpactText);
                if (GUILayout.Button("Resolver carta de situación", PrimaryButtonStyle()))
                    ResolveSituationCard();
            }
            else if (_pendingChoice == PendingChoice.Bureaucracy)
            {
                DrawDecisionDescription("BUROCRACIA",
                    "Elegí un bien privado para aplicar la acción.");
                foreach (var tile in State.Tiles.Where(t =>
                    (t.Category == TileCategory.Resource || t.Category == TileCategory.AgoraEntry) &&
                    t.State == GoodState.Private))
                    if (GUILayout.Button(tile.DisplayName + "  ·  #" + tile.Id, SecondaryButtonStyle()))
                        ResolveBureaucracy(tile.Id);
                if (GUILayout.Button("Pasar", SecondaryButtonStyle()))
                {
                    _pendingChoice = PendingChoice.None;
                    AdvanceTurn();
                }
            }
            else if (_pendingChoice == PendingChoice.Crowdfunding)
            {
                DrawDecisionDescription("CROWDFUNDING",
                    "Elegí a quién apoyar y definí el aporte de Bienestar.");
                _donationAmount = GUILayout.SelectionGrid(
                    _donationAmount - 1, new[] { "1", "2", "3" }, 3) + 1;
                foreach (var player in State.Players.Where(p =>
                    State.ActivePlayer != null && p.Id != State.ActivePlayer.Id))
                    if (GUILayout.Button(player.Name + "  ·  Bienestar " + player.Wellness,
                        SecondaryButtonStyle()))
                        ResolveCrowdfunding(player.Id, _donationAmount);
                if (GUILayout.Button("Pasar", SecondaryButtonStyle()))
                {
                    _pendingChoice = PendingChoice.None;
                    AdvanceTurn();
                }
            }
            else if (_pendingChoice == PendingChoice.Tragedy)
            {
                var candidates = State.Tiles.Where(t =>
                    t.State == GoodState.Common && t.Category != TileCategory.InalienableCommon).ToList();
                var requiredSelectionCount = Mathf.Min(3, candidates.Count);
                DrawDecisionDescription("TRAGEDIA DE LOS COMUNES",
                    "Seleccioná exactamente " + requiredSelectionCount +
                    " bienes comunes para confirmar la privatización.");
                GUILayout.Label("Seleccionados: " + _tragedySelection.Count +
                                " / " + requiredSelectionCount, SmallStyle());
                foreach (var tile in candidates)
                {
                    var selected = _tragedySelection.Contains(tile.Id);
                    var nextSelected = GUILayout.Toggle(selected,
                        tile.DisplayName + "  ·  #" + tile.Id, "Button");
                    if (nextSelected && !selected && _tragedySelection.Count < requiredSelectionCount)
                        _tragedySelection.Add(tile.Id);
                    else if (!nextSelected && selected)
                        _tragedySelection.Remove(tile.Id);
                }
                var wasEnabled = GUI.enabled;
                GUI.enabled = wasEnabled && _tragedySelection.Count == requiredSelectionCount;
                if (GUILayout.Button("Confirmar privatización colectiva", PrimaryButtonStyle()))
                    ResolveTragedy(_tragedySelection.ToList());
                GUI.enabled = wasEnabled;
            }
            else if (_pendingChoice == PendingChoice.AgoraVote)
            {
                DrawDecisionDescription("ASAMBLEA DEL ÁGORA",
                    "¿Qué categoría de bienes querés priorizar para la comunalización?");
                foreach (GoodType category in System.Enum.GetValues(typeof(GoodType)))
                    if (GUILayout.Button(category.ToString(), SecondaryButtonStyle()))
                        ResolveAgoraVote(category);
            }
            else if (_pendingChoice == PendingChoice.Rescue)
            {
                DrawDecisionDescription("RESCATE SOLIDARIO",
                    "La comunidad puede liberar a una persona detenida mediante Bienestar.");
                foreach (var victim in State.Players.Where(p => p.IsDetained))
                    foreach (var rescuer in State.Players.Where(p => p.Id != victim.Id))
                    {
                        var bail = ReputationRules.GetEffectiveBailCostPerRound(
                            victim, rescuer, State.Ruleset) * victim.DetentionRoundsLeft;
                        if (rescuer.Wellness > bail &&
                            GUILayout.Button(rescuer.Name + " rescata a " + victim.Name +
                                "  ·  " + bail + " Bienestar", SecondaryButtonStyle()))
                            ResolveRescue(rescuer.Id, victim.Id);
                    }
                if (GUILayout.Button("Continuar sin rescatar", SecondaryButtonStyle()))
                    SkipRescue();
            }
            else if (State.Phase == GamePhase.PlayerTurnReady && State.ActivePlayer != null &&
                     State.ActivePlayer.Controller == ControllerType.Human)
            {
                DrawDecisionDescription("TU TURNO",
                    "Elegí una acción. También podés pulsar ESPACIO para lanzar el dado.");
                if (State.ActivePlayer.InAgora &&
                    GUILayout.Button("Permanecer en el Ágora", SecondaryButtonStyle()))
                    ApplyTurnFlow(_rules.StayInAgora(State));

                if (State.NeighborhoodDecision == null && State.Ruleset == RulesetMode.Expanded &&
                    GUILayout.Button("Convocar referéndum vecinal", SecondaryButtonStyle()))
                    TriggerNeighborhoodDecision();

                if (State.NeighborhoodDecision != null &&
                    NeighborhoodDecisionRules.IsAtPollingStation(State, State.ActivePlayer) &&
                    !State.NeighborhoodDecision.VotesCast.Contains(State.ActivePlayer.Id) &&
                    GUILayout.Button("Votar en esta urna", SecondaryButtonStyle()))
                    ResolveNeighborhoodVote();

                if (GUILayout.Button("LANZAR DADO", PrimaryButtonStyle()))
                    UiRollActivePlayer();
                if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Space)
                {
                    Event.current.Use();
                    UiRollActivePlayer();
                }
            }
            else
            {
                DrawDecisionDescription("TURNO DE LA COMUNIDAD",
                    "La partida está procesando una acción de otro participante.");
            }

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private string GetDecisionHeading()
        {
            if (State.Phase == GamePhase.GlobalCard) return "Momento colectivo";
            switch (_pendingChoice)
            {
                case PendingChoice.NeighborhoodVote: return "Votación en urna";
                case PendingChoice.Resource: return "Transformar un bien";
                case PendingChoice.Situation: return "Carta de situación";
                case PendingChoice.Bureaucracy: return "Intervención burocrática";
                case PendingChoice.Crowdfunding: return "Apoyo entre participantes";
                case PendingChoice.Tragedy: return "Defensa de los comunes";
                case PendingChoice.AgoraVote: return "Decisión asamblearia";
                case PendingChoice.Rescue: return "Liberación solidaria";
                default: return State.Phase == GamePhase.PlayerTurnReady
                    ? "Preparar movimiento" : GetPhaseLabel();
            }
        }

        private void DrawDecisionDescription(string title, string description)
        {
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label(title, SectionStyle());
            GUILayout.Label(description, WordWrapStyle());
            GUILayout.EndVertical();
        }

        private void DrawCardPanel(string kicker, string title, string description, string impact)
        {
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label(kicker, SmallStyle());
            GUILayout.Label(title, TitleStyle());
            GUILayout.Label(description, WordWrapStyle());
            if (!string.IsNullOrEmpty(impact))
            {
                GUILayout.Space(4f);
                GUILayout.Label("IMPACTO", SectionStyle());
                GUILayout.Label(impact, WordWrapStyle());
            }
            GUILayout.EndVertical();
        }

        private void DrawGameOverPanel()
        {
            var rect = new Rect(Screen.width * 0.5f - 230f, Screen.height * 0.5f - 150f, 460f, 300f);
            GUILayout.BeginArea(rect, GUI.skin.window);
            GUILayout.FlexibleSpace();
            GUILayout.Label("COMMONSPOLY", TitleStyle());
            GUILayout.Label("PARTIDA FINALIZADA", SectionStyle());
            GUILayout.Label(State.Result.ToString(), TitleStyle());
            GUILayout.Label(State.ResultDetails ?? string.Empty, WordWrapStyle());
            GUILayout.FlexibleSpace();
            GUILayout.EndArea();
        }

        private void DrawCameraHint()
        {
            var rect = new Rect(14f, Screen.height - 28f, Screen.width - 28f, 20f);
            GUI.Label(rect,
                "CÁMARA · Botón derecho: rotar   ·   Botón central: desplazar   ·   Rueda: zoom   ·   INICIO: restablecer",
                SmallStyle());
        }

        private static GUIStyle TitleStyle()
        {
            return new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 16,
                wordWrap = true
            };
        }

        private static GUIStyle SectionStyle()
        {
            return new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 12,
                wordWrap = true
            };
        }

        private static GUIStyle MetricValueStyle()
        {
            return new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 13,
                wordWrap = true
            };
        }

        private static GUIStyle SmallStyle()
        {
            return new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                wordWrap = true
            };
        }

        private static GUIStyle WordWrapStyle()
        {
            return new GUIStyle(GUI.skin.label) { wordWrap = true };
        }

        private static GUIStyle PrimaryButtonStyle()
        {
            return new GUIStyle(GUI.skin.button)
            {
                fontStyle = FontStyle.Bold,
                fixedHeight = 38f,
                wordWrap = true,
                margin = new RectOffset(3, 3, 4, 4)
            };
        }

        private static GUIStyle SecondaryButtonStyle()
        {
            return new GUIStyle(GUI.skin.button)
            {
                fixedHeight = 30f,
                wordWrap = true,
                margin = new RectOffset(3, 3, 3, 3)
            };
        }
    }
}
