using System.Collections.Generic;
using System.Linq;
using Commonspoly.Core.Data;
using Commonspoly.Core.Domain;
using Commonspoly.Core.Rules;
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

        private readonly BasicGameRules _rules = new BasicGameRules();
        private readonly HashSet<int> _tragedySelection = new HashSet<int>();
        private CommonspolyBoardView3D _board;
        private PendingChoice _pendingChoice;
        private string _status = "Partida preparada.";
        private string _lastCardText = string.Empty;
        private Vector2 _scroll;
        private int _donationAmount = 1;
        private float _nextBotActionTime;

        private void Start()
        {
            var config = new NewGameConfig
            {
                Seed = randomSeed,
                Mode = gameMode,
                PlayerCount = playerCount,
                SpeculatorCount = speculatorCount,
                Difficulty = difficulty,
                Ruleset = ruleset
            };

            State = _rules.CreateNewGame(config);
            State.WeatherMode = weatherMode;
            State.WeatherIntensity = weatherIntensity;
            _board = GetComponent<CommonspolyBoardView3D>();
            if (_board == null) _board = gameObject.AddComponent<CommonspolyBoardView3D>();
            RefreshView();
        }

        private void Update()
        {
            if (State == null || State.Phase == GamePhase.GameOver) return;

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
                        _status = rescue.Message;
                        player = State.ActivePlayer;
                    }
                }
            }

            if (BotDecisionRules.ShouldWaitInAgora(player))
            {
                State = BotDecisionRules.WaitInAgora(State);
                _status = player.Name + " espera refuerzos en el Ágora (-1 Bienestar, +1 Reputación).";
                AdvanceTurn();
                return;
            }

            var shortcut = AgoraRules.TryBotShortcut(State);
            if (shortcut.Success)
            {
                State = shortcut.State;
                _status = shortcut.Message;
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
                _status = result.Message;
                return;
            }

            State = result.State;
            _status = result.Message + " Dado: " + result.Movement.DiceValue +
                      " · destino: " + result.Movement.ToPosition + ".";

            if (result.Movement.EnteredAgora)
            {
                var agora = AgoraRules.ResolveArrival(State);
                if (!agora.Success)
                {
                    _status = agora.Message;
                    RefreshView();
                    return;
                }
                State = agora.State;
                _status = agora.Message;
                if (State.PendingAgoraVote)
                    _pendingChoice = PendingChoice.AgoraVote;
                else if (State.Phase == GamePhase.RoundTransition)
                    FinishRound();
                RefreshView();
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
                        _status = botVote.Message;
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
                    _status = "Llegaste a una urna vecinal. Tu reputación determina el peso de tu voto.";
                    RefreshView();
                    return;
                }
            }

            var landing = TileLandingRules.Resolve(State);
            if (!landing.Success)
            {
                _status = landing.Message;
                RefreshView();
                return;
            }

            State = landing.State;
            _status = landing.Message;
            switch (landing.Kind)
            {
                case LandingResolutionKind.NeedsResourceDecision:
                    _pendingChoice = PendingChoice.Resource;
                    break;
                case LandingResolutionKind.NeedsSituationCard:
                    _pendingChoice = PendingChoice.Situation;
                    break;
                case LandingResolutionKind.NeedsBureaucracyDecision:
                    _pendingChoice = PendingChoice.Bureaucracy;
                    break;
                case LandingResolutionKind.NeedsCrowdfundingDecision:
                    _pendingChoice = PendingChoice.Crowdfunding;
                    _donationAmount = 1;
                    break;
                case LandingResolutionKind.NeedsTragedyDecision:
                    _pendingChoice = PendingChoice.Tragedy;
                    _tragedySelection.Clear();
                    break;
                default:
                    AdvanceTurn();
                    break;
            }
            RefreshView();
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
                    var candidates = TileLandingRules.Resolve(State).TragedyCandidateTileIds;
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
            var result = unlock
                ? ResourceActionRules.UnlockCurrentTile(State)
                : ResourceActionRules.PassCurrentTile(State);
            if (!result.Success)
            {
                _status = result.Message;
                return;
            }
            State = result.State;
            _status = result.Message;
            _pendingChoice = PendingChoice.None;
            if (!result.GameOver) AdvanceTurn();
            else RefreshView();
        }

        private void ResolveSituationCard()
        {
            var result = CardRuntimeRules.ApplyCurrentSituationCard(State);
            if (!result.Success)
            {
                _status = result.Message;
                return;
            }
            State = result.State;
            _status = result.Message;
            _pendingChoice = PendingChoice.None;
            AdvanceTurn();
        }

        private void ResolveBureaucracy(int tileId)
        {
            var result = TileLandingRules.ResolveBureaucracy(State, tileId);
            if (!result.Success)
            {
                _status = result.Message;
                _pendingChoice = PendingChoice.None;
                AdvanceTurn();
                return;
            }
            State = result.State;
            _status = result.Message;
            _pendingChoice = PendingChoice.None;
            AdvanceTurn();
        }

        private void ResolveCrowdfunding(string recipientId, int amount)
        {
            var result = TileLandingRules.ResolveCrowdfunding(State, recipientId, amount);
            if (!result.Success)
            {
                _status = result.Message;
                _pendingChoice = PendingChoice.None;
                AdvanceTurn();
                return;
            }
            State = result.State;
            _status = result.Message;
            _pendingChoice = PendingChoice.None;
            AdvanceTurn();
        }

        private void ResolveTragedy(IReadOnlyCollection<int> targets)
        {
            var result = TileLandingRules.ResolveTragedy(State, targets);
            if (!result.Success)
            {
                _status = result.Message;
                return;
            }
            State = result.State;
            _status = result.Message;
            _pendingChoice = PendingChoice.None;
            _tragedySelection.Clear();
            AdvanceTurn();
        }

        private void ResolveAgoraVote(GoodType category)
        {
            var result = AgoraRules.ExecuteInsurrection(State, category);
            if (!result.Success)
            {
                _status = result.Message;
                return;
            }
            State = result.State;
            _status = result.Message;
            _pendingChoice = PendingChoice.None;
            if (State.Phase == GamePhase.RoundTransition) FinishRound();
            RefreshView();
        }

        private void TriggerNeighborhoodDecision()
        {
            if (State == null || State.NeighborhoodDecision != null) return;
            State = NeighborhoodDecisionRules.Create(State);
            _status = "Referéndum vecinal convocado. Las urnas habilitadas son las casillas 4, 14, 24 y 31.";
            RefreshView();
        }

        private void ResolveNeighborhoodVote()
        {
            var phaseBeforeVote = State.Phase;
            var vote = NeighborhoodDecisionRules.CastCurrentPlayerVote(State);
            if (!vote.Success)
            {
                _status = vote.Message;
                return;
            }
            State = vote.State;
            _status = vote.Message;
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
            var result = TurnCycleRules.ResolveDetentionRescue(State, rescuerId, victimId);
            if (!result.Success)
            {
                _status = result.Message;
                return;
            }
            State = result.State;
            _status = result.Message;
            _pendingChoice = PendingChoice.None;
            FinishRound();
        }

        private void SkipRescue()
        {
            var result = TurnCycleRules.SkipDetentionRescue(State);
            if (!result.Success)
            {
                _status = result.Message;
                return;
            }
            State = result.State;
            _status = result.Message;
            _pendingChoice = PendingChoice.None;
            FinishRound();
        }

        private void AdvanceTurn()
        {
            if (State == null || State.Phase == GamePhase.GameOver) return;
            var result = _rules.TryAdvanceTurn(State);
            if (!result.Success)
            {
                _status = result.Message;
                RefreshView();
                return;
            }
            State = result.State;
            _status = result.Message;
            if (State.Phase == GamePhase.RoundTransition)
                FinishRound();
            else if (State.PendingDetentionRescue)
                _pendingChoice = PendingChoice.Rescue;
            RefreshView();
        }

        private void FinishRound()
        {
            var result = TurnCycleRules.FinishSpeculatorTurnAndStartNextRound(State);
            if (!result.Success)
            {
                _status = result.Message;
                RefreshView();
                return;
            }
            State = result.State;
            _status = result.Message;
            if (State.Phase == GamePhase.GlobalCard)
                _pendingChoice = PendingChoice.None;
            RefreshView();
        }

        private void AcknowledgeGlobalCard()
        {
            var result = CardRuntimeRules.AcknowledgeGlobalCard(State);
            if (!result.Success)
            {
                _status = result.Message;
                return;
            }
            State = result.State;
            _status = result.Message;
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

        private void RefreshView()
        {
            if (_board != null && State != null)
                _board.Render(State);
        }

        private void OnGUI()
        {
            if (State == null) return;
            GUILayout.BeginArea(new Rect(14f, 14f, 380f, Screen.height - 28f), GUI.skin.box);
            _scroll = GUILayout.BeginScrollView(_scroll);
            GUILayout.Label("COMMONSPOLY · PROTOTIPO UNITY", TitleStyle());
            GUILayout.Label("Ronda " + State.Round + " / 20   ·   " + State.Difficulty + "   ·   " + State.Ruleset);
            if (State.ActiveCrisis != null)
                GUILayout.Label("CRISIS: " + State.ActiveCrisis.Title + " · " + State.ActiveCrisis.TurnsRemaining + " turnos");
            if (State.ActiveWeatherEvent != null)
                GUILayout.Label("CLIMA: " + State.ActiveWeatherEvent.Title + " · " + State.ActiveWeatherEvent.TurnsRemaining + " turnos");
            else
            {
                var currentWeather = WeatherRules.ResolveWeather(State);
                GUILayout.Label("Clima: " + currentWeather.Label + " · intensidad " +
                                currentWeather.Intensity.ToString("0.00"));
            }
            GUILayout.Space(5f);

            if (State.Phase == GamePhase.GameOver)
            {
                GUILayout.Label("PARTIDA FINALIZADA: " + State.Result, TitleStyle());
                GUILayout.Label(State.ResultDetails ?? string.Empty, WordWrapStyle());
                GUILayout.EndScrollView();
                GUILayout.EndArea();
                return;
            }

            if (State.ActivePlayer != null)
            {
                var player = State.ActivePlayer;
                GUILayout.Label("Turno: " + player.Name + " (" + player.Controller + ")");
                GUILayout.Label("Bienestar: " + player.Wellness + "   ·   Legitimidad: " + player.Legitimacy +
                                "   ·   Reputación: " + player.NeighborhoodReputation);
                GUILayout.Label("Posición: " + player.Position +
                                (player.InAgora ? " · Ágora" : string.Empty) +
                                (player.IsDetained ? " · Detenida (" + player.DetentionRoundsLeft + ")" : string.Empty));
            }

            if (State.NeighborhoodDecision != null)
            {
                GUILayout.Label(State.NeighborhoodDecision.Title, TitleStyle());
                GUILayout.Label("Quórum: " +
                    State.NeighborhoodDecision.TrustAccumulated.ToString("0.00") + " / " +
                    State.NeighborhoodDecision.RequiredTrust.ToString("0.0") +
                    " · Votos: " + State.NeighborhoodDecision.VotesCast.Count, WordWrapStyle());
            }

            GUILayout.Space(7f);
            if (State.Phase == GamePhase.GlobalCard)
            {
                var card = CardCatalog.GlobalCards.Find(c => c.Id == State.CurrentGlobalCardId);
                if (card != null)
                {
                    GUILayout.Label(card.Title, TitleStyle());
                    GUILayout.Label(card.Description, WordWrapStyle());
                }
                if (GUILayout.Button("Aplicar carta global"))
                    AcknowledgeGlobalCard();
            }
            else if (_pendingChoice == PendingChoice.NeighborhoodVote)
            {
                GUILayout.Label("Urna vecinal", TitleStyle());
                GUILayout.Label("Tu reputación determina el peso y la confianza de este voto.", WordWrapStyle());
                if (GUILayout.Button("Emitir voto vecinal"))
                    ResolveNeighborhoodVote();
            }
            else if (_pendingChoice == PendingChoice.Resource)
            {
                GUILayout.Label("Decisión sobre el bien", TitleStyle());
                if (GUILayout.Button("Desprivatizar / comunalizar"))
                    ResolveResourceDecision(true);
                if (GUILayout.Button("Pasar"))
                    ResolveResourceDecision(false);
            }
            else if (_pendingChoice == PendingChoice.Situation)
            {
                var card = CardCatalog.SituationCards.Find(c => c.Id == State.CurrentSituationCardId);
                if (card != null)
                {
                    GUILayout.Label(card.Title, TitleStyle());
                    GUILayout.Label(card.Description, WordWrapStyle());
                    GUILayout.Label(card.ImpactText, WordWrapStyle());
                }
                if (GUILayout.Button("Resolver carta de situación"))
                    ResolveSituationCard();
            }
            else if (_pendingChoice == PendingChoice.Bureaucracy)
            {
                GUILayout.Label("Burocracia: elegir un bien privado", TitleStyle());
                foreach (var tile in State.Tiles.Where(t =>
                    (t.Category == TileCategory.Resource || t.Category == TileCategory.AgoraEntry) &&
                    t.State == GoodState.Private))
                    if (GUILayout.Button(tile.DisplayName + " (#" + tile.Id + ")"))
                        ResolveBureaucracy(tile.Id);
                if (GUILayout.Button("Pasar"))
                {
                    _pendingChoice = PendingChoice.None;
                    AdvanceTurn();
                }
            }
            else if (_pendingChoice == PendingChoice.Crowdfunding)
            {
                GUILayout.Label("Crowdfunding: apoyar a otra persona", TitleStyle());
                _donationAmount = GUILayout.SelectionGrid(_donationAmount - 1, new[] { "1", "2", "3" }, 3) + 1;
                foreach (var player in State.Players.Where(p => p.Id != State.ActivePlayer.Id))
                    if (GUILayout.Button(player.Name + " (Bienestar " + player.Wellness + ")"))
                        ResolveCrowdfunding(player.Id, _donationAmount);
                if (GUILayout.Button("Pasar"))
                {
                    _pendingChoice = PendingChoice.None;
                    AdvanceTurn();
                }
            }
            else if (_pendingChoice == PendingChoice.Tragedy)
            {
                GUILayout.Label("Tragedia: seleccionar bienes comunes (máximo 3)", TitleStyle());
                foreach (var tile in State.Tiles.Where(t =>
                    t.State == GoodState.Common && t.Category != TileCategory.InalienableCommon))
                {
                    var selected = _tragedySelection.Contains(tile.Id);
                    var nextSelected = GUILayout.Toggle(selected, tile.DisplayName + " (#" + tile.Id + ")");
                    if (nextSelected && !selected && _tragedySelection.Count < 3)
                        _tragedySelection.Add(tile.Id);
                    else if (!nextSelected && selected)
                        _tragedySelection.Remove(tile.Id);
                }
                if (GUILayout.Button("Confirmar selección"))
                    ResolveTragedy(_tragedySelection.ToList());
                if (GUILayout.Button("No sacrificar bienes"))
                    ResolveTragedy(new List<int>());
            }
            else if (_pendingChoice == PendingChoice.AgoraVote)
            {
                GUILayout.Label("Asamblea del Ágora: ¿qué categoría comunalizar?", TitleStyle());
                foreach (GoodType category in System.Enum.GetValues(typeof(GoodType)))
                    if (GUILayout.Button(category.ToString()))
                        ResolveAgoraVote(category);
            }
            else if (_pendingChoice == PendingChoice.Rescue)
            {
                GUILayout.Label("Rescate solidario", TitleStyle());
                foreach (var victim in State.Players.Where(p => p.IsDetained))
                    foreach (var rescuer in State.Players.Where(p => p.Id != victim.Id))
                    {
                        var bail = ReputationRules.GetEffectiveBailCostPerRound(victim, rescuer, State.Ruleset) *
                                   victim.DetentionRoundsLeft;
                        if (rescuer.Wellness > bail &&
                            GUILayout.Button(rescuer.Name + " rescata a " + victim.Name + " (" + bail + " Bienestar)"))
                            ResolveRescue(rescuer.Id, victim.Id);
                    }
                if (GUILayout.Button("Continuar sin rescatar"))
                    SkipRescue();
            }
            else if (State.Phase == GamePhase.PlayerTurnReady && State.ActivePlayer != null &&
                     State.ActivePlayer.Controller == ControllerType.Human)
            {
                if (State.NeighborhoodDecision == null && State.Ruleset == RulesetMode.Expanded &&
                    GUILayout.Button("Convocar referéndum vecinal"))
                    TriggerNeighborhoodDecision();

                if (State.NeighborhoodDecision != null &&
                    NeighborhoodDecisionRules.IsAtPollingStation(State, State.ActivePlayer) &&
                    !State.NeighborhoodDecision.VotesCast.Contains(State.ActivePlayer.Id) &&
                    GUILayout.Button("Votar en esta urna"))
                    ResolveNeighborhoodVote();

                if (GUILayout.Button("Lanzar dado"))
                    RollActivePlayer();
                GUILayout.Label("También puedes pulsar ESPACIO para tirar.", WordWrapStyle());
                if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Space)
                {
                    Event.current.Use();
                    RollActivePlayer();
                }
            }
            else
            {
                GUILayout.Label("Resolviendo turno de la comunidad…");
            }

            GUILayout.Space(8f);
            GUILayout.Label(_status, WordWrapStyle());
            GUILayout.EndScrollView();
            GUILayout.EndArea();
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

        private static GUIStyle WordWrapStyle()
        {
            return new GUIStyle(GUI.skin.label) { wordWrap = true };
        }
    }
}
