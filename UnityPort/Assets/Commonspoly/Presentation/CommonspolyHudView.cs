using System;
using System.Linq;
using System.Collections.Generic;
using Commonspoly.Core.Data;
using Commonspoly.Core.Domain;
using Commonspoly.Core.Rules;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Commonspoly.Presentation
{
    /// <summary>
    /// Runtime UI Toolkit overlay for desktop, Steam Deck and touch-sized displays.
    /// It only presents state and forwards player intent to CommonspolyGameSession.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CommonspolyHudView : MonoBehaviour
    {
        private static readonly Color PanelColor = new Color(0.035f, 0.055f, 0.065f, 0.96f);
        private static readonly Color CardColor = new Color(0.075f, 0.105f, 0.115f, 1f);
        private static readonly Color AccentColor = new Color(0.20f, 0.82f, 0.65f, 1f);
        private static readonly Color TextColor = new Color(0.91f, 0.95f, 0.94f, 1f);
        private static readonly Color MutedColor = new Color(0.63f, 0.72f, 0.72f, 1f);

        private CommonspolyGameSession _session;
        private UIDocument _document;
        private PanelSettings _runtimePanelSettings;
        private VisualElement _root;
        private VisualElement _communityPanel;
        private VisualElement _actionPanel;
        private VisualElement _mobileTabs;
        private bool _compactLayout;
        private bool _pauseMenuVisible;
        private int _mobileTab;
        private int _nextTabIndex;
        private readonly System.Collections.Generic.List<Button> _navigableButtons = new System.Collections.Generic.List<Button>();
        private int _gamepadSelection = -1;
        private Vector2 _lastGamepadDirection;
        private float _nextGamepadRepeatTime;
        private readonly List<CommonspolyHistoryEntry> _eventHistory = new List<CommonspolyHistoryEntry>();
        private GameState _historySnapshot;
        private bool _historyVisible;
        private bool _tutorialVisible;
        private int _tutorialPage;
        private const int MaxHistoryEntries = 100;

        public bool IsAvailable => _root != null;

        private static string L(string key, string fallback)
        {
            return CommonspolyLocalization.Get(key, fallback);
        }

        private void OnEnable()
        {
            CommonspolyLocalization.LocaleChanged += OnLocaleChanged;
        }

        private void OnDisable()
        {
            CommonspolyLocalization.LocaleChanged -= OnLocaleChanged;
        }

        private void OnLocaleChanged()
        {
            if (_session != null) Render();
        }

        public void Initialize(CommonspolyGameSession session)
        {
            _session = session;
            EnsureDocument();
            Render();
        }

        private void EnsureDocument()
        {
            _document = GetComponent<UIDocument>();
            if (_document == null)
                _document = gameObject.AddComponent<UIDocument>();

            // Re-enable after assigning PanelSettings so UIDocument builds its runtime panel
            // with a valid configuration rather than initializing with a null panel reference.
            _document.enabled = false;
            if (_document.panelSettings == null)
            {
                _runtimePanelSettings = ScriptableObject.CreateInstance<PanelSettings>();
                _runtimePanelSettings.name = "Commonspoly_RuntimePanelSettings";
                _runtimePanelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                _runtimePanelSettings.referenceResolution = new Vector2(1920f, 1080f);
                _runtimePanelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                _runtimePanelSettings.match = 0.5f;
                _document.panelSettings = _runtimePanelSettings;
            }

            _document.sortingOrder = 20f;
            _document.enabled = true;
            _root = _document.rootVisualElement;
            if (_root == null) return;

            _root.pickingMode = PickingMode.Position;
            _root.style.position = Position.Absolute;
            _root.style.left = 0;
            _root.style.right = 0;
            _root.style.top = 0;
            _root.style.bottom = 0;
            _root.style.flexGrow = 1;
        }

        private void Update()
        {
            if (_root == null || _session == null) return;
            var compact = Screen.width < 900 || Screen.width < Screen.height;
            if (compact != _compactLayout)
            {
                _compactLayout = compact;
                Render();
            }

            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.escapeKey.wasPressedThisFrame)
                    TogglePauseMenu();
                else if (keyboard.tabKey.wasPressedThisFrame)
                    MoveGamepadFocus(keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed ? -1 : 1);
                else if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame ||
                         keyboard.spaceKey.wasPressedThisFrame)
                    ActivateFocusedButton();
            }

            UpdateGamepadNavigation();
        }

        public void Render()
        {
            if (_session == null) return;
            if (_root == null)
            {
                EnsureDocument();
                if (_root == null) return;
            }

            var state = _session.State;
            if (state == null) return;
            CaptureEventHistory(state);

            _compactLayout = Screen.width < 900 || Screen.width < Screen.height;
            _root.Clear();
            _nextTabIndex = 0;
            _navigableButtons.Clear();
            _gamepadSelection = -1;
            _root.style.backgroundColor = Color.clear;

            BuildTopBar(state);

            if (state.Phase == GamePhase.GameOver)
            {
                BuildGameOver(state);
                if (_historyVisible) BuildHistoryOverlay();
                if (_tutorialVisible) BuildTutorialOverlay();
                BuildCameraHint();
                CacheNavigableButtons();
                return;
            }

            _communityPanel = BuildPanel("COMMUNITY_PANEL");
            BuildCommunityContents(_communityPanel, state);
            _actionPanel = BuildPanel("ACTION_PANEL");
            BuildActionContents(_actionPanel, state);

            _root.Add(_communityPanel);
            _root.Add(_actionPanel);

            if (_compactLayout)
            {
                BuildMobileTabs();
                ApplyMobileTab();
            }
            else
            {
                _communityPanel.style.display = DisplayStyle.Flex;
                _actionPanel.style.display = DisplayStyle.Flex;
            }

            BuildCameraHint();
            if (_pauseMenuVisible) BuildPauseOverlay();
            if (_historyVisible) BuildHistoryOverlay();
            if (_tutorialVisible) BuildTutorialOverlay();
            CacheNavigableButtons();
        }

        private void CacheNavigableButtons()
        {
            _navigableButtons.Clear();
            if (_root == null) return;
            _navigableButtons.AddRange(_root.Query<Button>().ToList()
                .Where(button => button.enabledInHierarchy &&
                                button.resolvedStyle.display != DisplayStyle.None));
            if (_navigableButtons.Count > 0)
            {
                _gamepadSelection = Mathf.Clamp(_gamepadSelection, 0, _navigableButtons.Count - 1);
                _navigableButtons[_gamepadSelection].Focus();
            }
        }

        private void UpdateGamepadNavigation()
        {
            if (_root == null || _navigableButtons.Count == 0) return;
            var gamepad = Gamepad.current;
            if (gamepad == null) return;

            var direction = gamepad.dpad.ReadValue();
            if (direction.sqrMagnitude < 0.25f)
                direction = gamepad.leftStick.ReadValue();

            var vertical = Mathf.Abs(direction.y) > 0.55f;
            var horizontal = Mathf.Abs(direction.x) > 0.55f;
            if (vertical || horizontal)
            {
                var repeat = Time.unscaledTime >= _nextGamepadRepeatTime;
                var changedDirection = Vector2.Dot(direction.normalized, _lastGamepadDirection.normalized) < 0.8f;
                if (repeat || changedDirection)
                {
                    if (vertical)
                        MoveGamepadFocus(direction.y > 0 ? -1 : 1);
                    else if (_compactLayout)
                    {
                        _mobileTab = direction.x > 0 ? 1 : 0;
                        ApplyMobileTab();
                        CacheNavigableButtons();
                    }
                    _nextGamepadRepeatTime = Time.unscaledTime + 0.22f;
                    _lastGamepadDirection = direction;
                }
            }
            else
            {
                _lastGamepadDirection = Vector2.zero;
                _nextGamepadRepeatTime = 0f;
            }

            if (gamepad.buttonSouth.wasPressedThisFrame)
                ActivateFocusedButton();

            if (gamepad.startButton.wasPressedThisFrame && _session != null &&
                _session.State != null && _session.State.Mode != GameMode.OnlineMultiplayer)
                TogglePauseMenu();

            if (gamepad.leftShoulder.wasPressedThisFrame && _compactLayout)
            {
                _mobileTab = 0;
                ApplyMobileTab();
                CacheNavigableButtons();
            }
            else if (gamepad.rightShoulder.wasPressedThisFrame && _compactLayout)
            {
                _mobileTab = 1;
                ApplyMobileTab();
                CacheNavigableButtons();
            }

            if (gamepad.buttonEast.wasPressedThisFrame && _compactLayout)
            {
                _mobileTab = 1 - _mobileTab;
                ApplyMobileTab();
                CacheNavigableButtons();
            }
        }

        private void MoveGamepadFocus(int delta)
        {
            if (_navigableButtons.Count == 0) return;
            if (_gamepadSelection < 0 || _gamepadSelection >= _navigableButtons.Count)
                _gamepadSelection = delta >= 0 ? -1 : 0;
            _gamepadSelection = (_gamepadSelection + delta + _navigableButtons.Count) %
                                _navigableButtons.Count;
            _navigableButtons[_gamepadSelection].Focus();
        }

        private void ActivateFocusedButton()
        {
            if (_gamepadSelection < 0 || _gamepadSelection >= _navigableButtons.Count)
                return;
            var button = _navigableButtons[_gamepadSelection];
            if (button != null && button.enabledInHierarchy)
                button.clickable?.SimulateSingleClick();
        }

        private void BuildTopBar(GameState state)
        {
            var header = new VisualElement();
            header.name = "CommonspolyTopBar";
            header.style.position = Position.Absolute;
            header.style.left = 12;
            header.style.right = 12;
            header.style.top = 10;
            header.style.height = 76;
            header.style.paddingLeft = 14;
            header.style.paddingRight = 14;
            header.style.paddingTop = 8;
            header.style.paddingBottom = 7;
            header.style.backgroundColor = CommonspolyAccessibility.HighContrast ? Color.black : PanelColor;
            header.style.borderBottomWidth = 2;
            header.style.borderBottomColor = AccentColor;
            header.style.flexDirection = FlexDirection.Row;
            header.style.alignItems = Align.Center;

            var identity = new VisualElement();
            identity.style.width = new Length(_compactLayout ? 42 : 22, LengthUnit.Percent);
            identity.Add(MakeLabel("COMMONSPOLY", _compactLayout ? 16 : 20, true, TextColor));
            if (!_compactLayout)
                identity.Add(MakeLabel(L("hud.cooperative_game", "JUEGO COOPERATIVO"), 10, true, AccentColor));
            header.Add(identity);

            var metrics = new VisualElement();
            metrics.style.flexDirection = FlexDirection.Row;
            metrics.style.flexGrow = 1;
            metrics.style.justifyContent = Justify.SpaceAround;
            metrics.Add(MakeMetric(L("hud.round", "RONDA"), state.Round + " / 20"));
            if (!_compactLayout)
            {
                metrics.Add(MakeMetric(L("hud.mode", "MODO"), GetEnumLabel("hud.mode.value.", state.Mode.ToString())));
                metrics.Add(MakeMetric(L("hud.difficulty", "DIFICULTAD"), GetEnumLabel("hud.difficulty.value.", state.Difficulty.ToString())));
                metrics.Add(MakeMetric(L("hud.rules", "REGLAS"), GetEnumLabel("hud.rules.value.", state.Ruleset.ToString())));
            }
            header.Add(metrics);

            if (!_compactLayout)
            {
                var active = state.ActivePlayer == null ? "—" : state.ActivePlayer.Name;
                var turn = new VisualElement();
                turn.style.width = new Length(22, LengthUnit.Percent);
                turn.Add(MakeLabel(L("hud.current_turn", "TURNO ACTUAL"), 10, true, MutedColor));
                turn.Add(MakeLabel(active, 15, true, TextColor));
                header.Add(turn);
            }

            var atmosphere = MakeLabel(GetAtmosphereSummary(state), 10, false, MutedColor);
            atmosphere.tooltip = GetAtmosphereDescription(state);
            atmosphere.style.position = Position.Absolute;
            atmosphere.style.left = 14;
            atmosphere.style.bottom = 4;
            atmosphere.style.right = _compactLayout ? 14 : 180;
            header.Add(atmosphere);

            var smallerTextButton = MakeButton("A−", DecreaseTextScale, false);
            smallerTextButton.tooltip = L("ui.text_size.decrease", "Reducir tamaño del texto");
            smallerTextButton.style.minWidth = 34;
            header.Add(smallerTextButton);
            var largerTextButton = MakeButton("A+", IncreaseTextScale, false);
            largerTextButton.tooltip = L("ui.text_size.increase", "Aumentar tamaño del texto");
            largerTextButton.style.minWidth = 34;
            header.Add(largerTextButton);
            var contrastButton = MakeButton(CommonspolyAccessibility.HighContrast ? "HC ✓" : "HC", ToggleHighContrast, false);
            contrastButton.tooltip = L("ui.high_contrast", "Alto contraste") +
                (CommonspolyAccessibility.HighContrast ? " · " + L("ui.enabled", "activado") : " · " + L("ui.disabled", "desactivado"));
            contrastButton.style.minWidth = 42;
            header.Add(contrastButton);

            var historyButton = MakeButton(L("hud.history", "HISTORIAL"), ToggleHistory, false);
            historyButton.name = "CommonspolyHistoryButton";
            historyButton.style.minHeight = 34;
            header.Add(historyButton);
            var tutorialButton = MakeButton(L("hud.help", "AYUDA"), ToggleTutorial, false);
            tutorialButton.name = "CommonspolyTutorialButton";
            tutorialButton.style.minHeight = 34;
            header.Add(tutorialButton);

            if (state.Mode != GameMode.OnlineMultiplayer && state.Phase != GamePhase.GameOver)
            {
                var pauseButton = MakeButton("Ⅱ", TogglePauseMenu, false);
                pauseButton.tooltip = L("hud.pause", "Pausar partida");
                pauseButton.name = "CommonspolyPauseButton";
                pauseButton.style.width = 42;
                pauseButton.style.minHeight = 34;
                header.Add(pauseButton);
            }

            if (!_compactLayout)
            {
                var phase = MakeLabel(GetPhaseLabel(state.Phase), 10, true, AccentColor);
                phase.style.position = Position.Absolute;
                phase.style.right = 14;
                phase.style.bottom = 4;
                header.Add(phase);
            }

            _root.Add(header);
        }

        private void CaptureEventHistory(GameState state)
        {
            if (state == null) return;
            if (_historySnapshot == null)
            {
                _historySnapshot = state.DeepClone();
                AddHistoryEntry(L("history.match.started", "PARTIDA INICIADA"), CommonspolyLocalization.Format("history.round.started", "Comienza la ronda {0}.", state.Round));
                return;
            }

            if (_historySnapshot.Tiles != null && state.Tiles != null)
            {
                foreach (var tile in state.Tiles)
                {
                    var previous = _historySnapshot.Tiles.FirstOrDefault(item => item.Id == tile.Id);
                    if (previous == null || previous.State == tile.State) continue;
                    AddHistoryEntry(L("history.good.transformed", "TRANSFORMACIÓN DE BIEN"),
                        CommonspolyLocalization.Format("history.good.transformed.detail",
                            "{0} · {1} → {2}.", CommonspolyBoardText.Name(tile),
                            GoodStateLabel(previous.State), GoodStateLabel(tile.State)));
                }
            }

            var oldCrisis = _historySnapshot.ActiveCrisis;
            var newCrisis = state.ActiveCrisis;
            if (!string.Equals(
                    oldCrisis == null ? null : oldCrisis.Id,
                    newCrisis == null ? null : newCrisis.Id,
                    StringComparison.Ordinal))
            {
                if (oldCrisis != null)
                    AddEnvironmentalHistoryEntry(
                        "history.crisis.ended", "FIN DE CRISIS", "CRISIS ENDED",
                        "history.event.ended.detail",
                        "{0} · acontecimiento finalizado o reemplazado.",
                        "{0} · event ended or replaced.",
                        false, oldCrisis.Id, DynamicWeatherEventKind.Drought,
                        oldCrisis.Title, 0, true);
                if (newCrisis != null)
                    AddEnvironmentalHistoryEntry(
                        "history.crisis.started", "NUEVA CRISIS", "NEW CRISIS",
                        "history.event.remaining",
                        "{0} · {1} turnos restantes.",
                        "{0} · {1} turns remaining.",
                        false, newCrisis.Id, DynamicWeatherEventKind.Drought,
                        newCrisis.Title, newCrisis.TurnsRemaining, false);
            }
            else if (newCrisis != null && oldCrisis != null &&
                     newCrisis.TurnsRemaining != oldCrisis.TurnsRemaining)
            {
                AddEnvironmentalHistoryEntry(
                    "history.crisis.updated", "ACTUALIZACIÓN DE CRISIS", "CRISIS UPDATED",
                    "history.event.remaining",
                    "{0} · {1} turnos restantes.",
                    "{0} · {1} turns remaining.",
                    false, newCrisis.Id, DynamicWeatherEventKind.Drought,
                    newCrisis.Title, newCrisis.TurnsRemaining, false);
            }

            var oldWeather = _historySnapshot.ActiveWeatherEvent;
            var newWeather = state.ActiveWeatherEvent;
            if (!string.Equals(
                    oldWeather == null ? null : oldWeather.Id,
                    newWeather == null ? null : newWeather.Id,
                    StringComparison.Ordinal))
            {
                if (oldWeather != null)
                    AddEnvironmentalHistoryEntry(
                        "history.weather.ended", "FIN DE EVENTO CLIMÁTICO", "WEATHER EVENT ENDED",
                        "history.event.ended.detail",
                        "{0} · acontecimiento finalizado o reemplazado.",
                        "{0} · event ended or replaced.",
                        true, oldWeather.Id, oldWeather.Kind,
                        oldWeather.Title, 0, true);
                if (newWeather != null)
                    AddEnvironmentalHistoryEntry(
                        "history.weather.started", "NUEVO EVENTO CLIMÁTICO", "NEW WEATHER EVENT",
                        "history.event.remaining",
                        "{0} · {1} turnos restantes.",
                        "{0} · {1} turns remaining.",
                        true, newWeather.Id, newWeather.Kind,
                        newWeather.Title, newWeather.TurnsRemaining, false);
            }
            else if (newWeather != null && oldWeather != null &&
                     newWeather.TurnsRemaining != oldWeather.TurnsRemaining)
            {
                AddEnvironmentalHistoryEntry(
                    "history.weather.updated", "ACTUALIZACIÓN CLIMÁTICA", "WEATHER UPDATED",
                    "history.event.remaining",
                    "{0} · {1} turnos restantes.",
                    "{0} · {1} turns remaining.",
                    true, newWeather.Id, newWeather.Kind,
                    newWeather.Title, newWeather.TurnsRemaining, false);
            }

            if (_historySnapshot.Round != state.Round)
                AddHistoryEntry(L("history.round.new", "NUEVA RONDA"), CommonspolyLocalization.Format("history.round.progress", "La partida avanza a la ronda {0} / 20.", state.Round));
            if (_historySnapshot.Phase != GamePhase.GameOver && state.Phase == GamePhase.GameOver)
                AddHistoryEntry(L("hud.game_over", "PARTIDA FINALIZADA"), GetLocalizedResultDetails(state));

            _historySnapshot = state.DeepClone();
        }

        private void AddHistoryEntry(string heading, string details)
        {
            var round = _session != null && _session.State != null ? _session.State.Round : 1;
            _eventHistory.Insert(0, CommonspolyHistoryEntry.Literal(round, heading, details));
            TrimHistoryEntries();
        }

        private void AddEnvironmentalHistoryEntry(
            string headingKey,
            string headingSpanish,
            string headingEnglish,
            string detailKey,
            string detailSpanish,
            string detailEnglish,
            bool isWeather,
            string eventId,
            DynamicWeatherEventKind weatherKind,
            string eventTitleSpanish,
            int turnsRemaining,
            bool ended)
        {
            var round = _session != null && _session.State != null ? _session.State.Round : 1;
            _eventHistory.Insert(0, CommonspolyHistoryEntry.Environmental(
                round, headingKey, headingSpanish, headingEnglish,
                detailKey, detailSpanish, detailEnglish, isWeather,
                eventId, weatherKind, eventTitleSpanish, turnsRemaining, ended));
            TrimHistoryEntries();
        }

        private void TrimHistoryEntries()
        {
            if (_eventHistory.Count > MaxHistoryEntries)
                _eventHistory.RemoveRange(MaxHistoryEntries, _eventHistory.Count - MaxHistoryEntries);
        }

        private static string GoodStateLabel(GoodState state)
        {
            switch (state)
            {
                case GoodState.Private: return L("hud.good_state.private", "PRIVADO");
                case GoodState.Public: return L("hud.good_state.public", "PÚBLICO");
                case GoodState.Common: return L("hud.good_state.common", "COMÚN");
                default: return state.ToString().ToUpperInvariant();
            }
        }

        private static readonly string[] TutorialTitleKeys =
        {
            "tutorial.1.title",
            "tutorial.2.title",
            "tutorial.3.title",
            "tutorial.4.title",
            "tutorial.5.title",
            "tutorial.6.title",
            "tutorial.7.title",
        };
        private static readonly string[] TutorialTitleFallbacks =
        {
            "OBJETIVO COLECTIVO",
            "BIENESTAR Y LEGITIMIDAD",
            "LOS BIENES COMUNES",
            "TURNO Y MOVIMIENTO",
            "CARTAS Y ACONTECIMIENTOS",
            "ÁGORA Y DECISIONES COLECTIVAS",
            "AYUDA DURANTE LA PARTIDA",
        };
        private static readonly string[] TutorialBodyKeys =
        {
            "tutorial.1.body",
            "tutorial.2.body",
            "tutorial.3.body",
            "tutorial.4.body",
            "tutorial.5.body",
            "tutorial.6.body",
            "tutorial.7.body",
        };
        private static readonly string[] TutorialBodyFallbacks =
        {
            "Commonspoly es un juego cooperativo. La comunidad debe organizarse para ampliar y sostener los bienes comunes, fortalecer el bienestar y construir legitimidad. La partida se desarrolla durante un máximo de 20 rondas. Las condiciones exactas de victoria o derrota dependen del reglamento seleccionado.",
            "BIENESTAR representa la capacidad material para afrontar decisiones y situaciones. LEGITIMIDAD expresa el reconocimiento y la fuerza colectiva. Observá los indicadores de cada participante y los objetivos compartidos: una decisión puede beneficiar a una persona y afectar al conjunto.",
            "Los bienes pueden ser PRIVADOS, PÚBLICOS o COMUNES. Las acciones de juego pueden transformar su estado. La comunalización amplía la gestión compartida; algunas cartas o decisiones pueden poner bienes comunes en riesgo. Consultá el tablero y el historial para seguir cada transformación.",
            "En tu turno, usá LANZAR DADO para moverte por el tablero. Al llegar a una casilla, leé la información y resolvé la decisión que aparezca. Algunas acciones son obligatorias y otras opcionales. En partidas locales, respetá el orden de participantes; en modo individual, la IA controla los demás personajes.",
            "Las cartas de situación y globales introducen efectos y decisiones. También pueden aparecer crisis y acontecimientos climáticos con duración limitada. Revisá sus avisos en el tablero y el panel de acontecimientos activos. El HISTORIAL conserva los cambios observados durante esta partida.",
            "El Ágora reúne decisiones de alcance colectivo. Según la situación, podrás votar, impulsar una insurrección o decidir cómo actuar. Las consultas vecinales y las acciones solidarias requieren mirar el estado de la comunidad, no solamente los recursos propios.",
            "Usá HISTORIAL para revisar acontecimientos anteriores. La pestaña COMUNIDAD muestra participantes, recursos e indicadores; DECISIONES reúne las acciones disponibles. Teclado: TAB para recorrer, ENTER o ESPACIO para activar, ESC para pausa. Con mando: cruceta para recorrer, A para activar y START para pausa.",
        };

        private void ToggleTutorial()
        {
            _tutorialVisible = !_tutorialVisible;
            if (_tutorialVisible) _historyVisible = false;
            Render();
        }

        private void ChangeTutorialPage(int delta)
        {
            _tutorialPage = Mathf.Clamp(_tutorialPage + delta, 0, TutorialTitleKeys.Length - 1);
            Render();
        }

        private void BuildTutorialOverlay()
        {
            var page = Mathf.Clamp(_tutorialPage, 0, TutorialTitleKeys.Length - 1);
            var overlay = new VisualElement { name = "CommonspolyTutorialOverlay" };
            overlay.style.position = Position.Absolute;
            overlay.style.left = new Length(_compactLayout ? 5 : 22, LengthUnit.Percent);
            overlay.style.right = new Length(_compactLayout ? 5 : 22, LengthUnit.Percent);
            overlay.style.top = new Length(_compactLayout ? 12 : 16, LengthUnit.Percent);
            overlay.style.bottom = new Length(_compactLayout ? 12 : 16, LengthUnit.Percent);
            overlay.style.backgroundColor = CommonspolyAccessibility.HighContrast ? Color.black : PanelColor;
            overlay.style.paddingLeft = 20;
            overlay.style.paddingRight = 20;
            overlay.style.paddingTop = 18;
            overlay.style.paddingBottom = 16;
            overlay.style.borderTopWidth = 2;
            overlay.style.borderBottomWidth = 2;
            overlay.style.borderLeftWidth = 2;
            overlay.style.borderRightWidth = 2;
            overlay.style.borderTopColor = AccentColor;
            overlay.style.borderBottomColor = AccentColor;
            overlay.style.borderLeftColor = AccentColor;
            overlay.style.borderRightColor = AccentColor;
            overlay.Add(MakeLabel(L("hud.guide", "GUÍA DE JUEGO") + " · " + (page + 1) + " / " + TutorialTitleKeys.Length,
                10, true, MutedColor));
            overlay.Add(MakeLabel(L(TutorialTitleKeys[page], TutorialTitleFallbacks[page]), 20, true, AccentColor));
            var body = MakeLabel(L(TutorialBodyKeys[page], TutorialBodyFallbacks[page]), 13, false, TextColor);
            body.style.marginTop = 12;
            body.style.flexGrow = 1;
            overlay.Add(body);
            var navigation = new VisualElement();
            navigation.style.flexDirection = FlexDirection.Row;
            navigation.style.justifyContent = Justify.SpaceBetween;
            navigation.style.alignItems = Align.Center;
            navigation.Add(MakeButton(L("hud.previous", "← ANTERIOR"), () => ChangeTutorialPage(-1), false, page > 0));
            navigation.Add(MakeButton(L("hud.next", "SIGUIENTE →"), () => ChangeTutorialPage(1), true,
                page < TutorialTitleKeys.Length - 1));
            overlay.Add(navigation);
            overlay.Add(MakeButton(L("ui.close_help", "CERRAR AYUDA"), ToggleTutorial, false));
            _root.Add(overlay);
        }

        private void ToggleHistory()
        {
            _historyVisible = !_historyVisible;
            Render();
        }

        private void BuildHistoryOverlay()
        {
            var overlay = new VisualElement { name = "CommonspolyEventHistory" };
            overlay.style.position = Position.Absolute;
            overlay.style.left = new Length(_compactLayout ? 5 : 24, LengthUnit.Percent);
            overlay.style.right = new Length(_compactLayout ? 5 : 24, LengthUnit.Percent);
            overlay.style.top = new Length(_compactLayout ? 12 : 16, LengthUnit.Percent);
            overlay.style.bottom = new Length(_compactLayout ? 12 : 16, LengthUnit.Percent);
            overlay.style.backgroundColor = CommonspolyAccessibility.HighContrast ? Color.black : PanelColor;
            overlay.style.paddingLeft = 18;
            overlay.style.paddingRight = 18;
            overlay.style.paddingTop = 16;
            overlay.style.paddingBottom = 16;
            overlay.style.borderTopWidth = 2;
            overlay.style.borderBottomWidth = 2;
            overlay.style.borderLeftWidth = 2;
            overlay.style.borderRightWidth = 2;
            overlay.style.borderTopColor = AccentColor;
            overlay.style.borderBottomColor = AccentColor;
            overlay.style.borderLeftColor = AccentColor;
            overlay.style.borderRightColor = AccentColor;
            overlay.Add(MakeLabel(L("hud.history.title", "HISTORIAL DE ACONTECIMIENTOS"), 18, true, AccentColor));
            overlay.Add(MakeLabel(CommonspolyLocalization.Format("hud.history.description", "Registro de esta partida · hasta {0} entradas recientes.", MaxHistoryEntries),
                10, false, MutedColor));
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.flexGrow = 1;
            scroll.style.marginTop = 8;
            foreach (var entry in _eventHistory)
            {
                var card = MakeCard();
                foreach (var line in entry.Render().Split('\n'))
                {
                    var roundPrefix = L("history.entry.round.prefix", "Ronda");
                    var isRoundMarker = line.StartsWith(roundPrefix, StringComparison.OrdinalIgnoreCase);
                    card.Add(MakeLabel(line, 11, isRoundMarker,
                        isRoundMarker ? AccentColor : TextColor));
                }
                scroll.Add(card);
            }
            if (_eventHistory.Count == 0)
                scroll.Add(MakeLabel(L("hud.history.empty", "Todavía no se registraron acontecimientos."), 12, false, MutedColor));

            scroll.Add(MakeLabel(L("hud.history.reputation.title", "HISTORIAL DE REPUTACIÓN VECINAL"),
                14, true, AccentColor));
            var reputationEntries = new List<Tuple<string, ReputationEvent>>();
            foreach (var player in _session.State.Players)
            {
                if (player == null || player.ReputationHistory == null) continue;
                foreach (var reputationEvent in player.ReputationHistory)
                    if (reputationEvent != null)
                        reputationEntries.Add(Tuple.Create(player.Name ?? string.Empty, reputationEvent));
            }
            foreach (var item in reputationEntries
                .OrderByDescending(x => x.Item2.Round)
                .Take(40))
            {
                var reputationCard = MakeCard();
                var delta = item.Item2.Delta > 0 ? "+" + item.Item2.Delta : item.Item2.Delta.ToString();
                reputationCard.Add(MakeLabel(CommonspolyLocalization.Format(
                    "history.reputation.entry",
                    "{0} · Ronda {1} · {2} reputación",
                    item.Item1, item.Item2.Round, delta), 11, true, TextColor));
                reputationCard.Add(MakeLabel(CommonspolyReputationText.LocalizeReason(item.Item2),
                    10, false, MutedColor));
                scroll.Add(reputationCard);
            }
            if (reputationEntries.Count == 0)
                scroll.Add(MakeLabel(L("hud.history.reputation.empty",
                    "Todavía no hay cambios de reputación registrados."), 11, false, MutedColor));
            overlay.Add(scroll);
            overlay.Add(MakeButton(L("hud.history.close", "CERRAR HISTORIAL"), ToggleHistory, true));
            _root.Add(overlay);
        }

        private void TogglePauseMenu()
        {
            if (_session == null || _session.State == null ||
                _session.State.Phase == GamePhase.GameOver) return;
            _pauseMenuVisible = !_pauseMenuVisible;
            _session.UiSetPaused(_pauseMenuVisible);
            Render();
        }

        private void BuildPauseOverlay()
        {
            var overlay = new VisualElement { name = "CommonspolyPauseOverlay" };
            overlay.style.position = Position.Absolute;
            overlay.style.left = new Length(18, LengthUnit.Percent);
            overlay.style.right = new Length(18, LengthUnit.Percent);
            overlay.style.top = new Length(22, LengthUnit.Percent);
            overlay.style.bottom = new Length(22, LengthUnit.Percent);
            overlay.style.backgroundColor = CommonspolyAccessibility.HighContrast ? Color.black : PanelColor;
            overlay.style.paddingLeft = 24;
            overlay.style.paddingRight = 24;
            overlay.style.paddingTop = 22;
            overlay.style.paddingBottom = 22;
            overlay.style.borderTopWidth = 2;
            overlay.style.borderBottomWidth = 2;
            overlay.style.borderLeftWidth = 2;
            overlay.style.borderRightWidth = 2;
            overlay.style.borderTopColor = AccentColor;
            overlay.style.borderBottomColor = AccentColor;
            overlay.style.borderLeftColor = AccentColor;
            overlay.style.borderRightColor = AccentColor;
            overlay.style.alignItems = Align.Center;
            overlay.style.justifyContent = Justify.Center;
            overlay.Add(MakeLabel(L("hud.pause.title", "PARTIDA EN PAUSA"), 22, true, AccentColor));
            overlay.Add(MakeLabel(L("hud.pause.description", "La partida y las decisiones locales están detenidas."), 12, false, TextColor));
            overlay.Add(MakeButton(L("hud.resume", "CONTINUAR"), TogglePauseMenu, true));
            if (_session.HasPreservedLocalSave)
            {
                overlay.Add(MakeLabel(
                    L("hud.save.preserved", "La partida guardada anterior no pudo reanudarse y se mantiene intacta."),
                    11, false, MutedColor));
                overlay.Add(MakeButton(
                    L("hud.save.discard_previous", "DESCARTAR GUARDADO ANTERIOR Y GUARDAR ESTA PARTIDA"),
                    () =>
                    {
                        _session.UiDiscardPreservedLocalSave();
                        _pauseMenuVisible = false;
                        _session.UiSetPaused(false);
                        Render();
                    },
                    false));
            }
            overlay.Add(MakeButton(L("hud.main_menu", "VOLVER AL MENÚ PRINCIPAL"), ReturnToMainMenu, false));
            _root.Add(overlay);
        }

        private void ReturnToMainMenu()
        {
            _session?.UiSetPaused(false);
            int index = UnityEngine.SceneManagement.SceneUtility.GetBuildIndexByScenePath(
                CommonspolyMainMenuView.MainMenuScenePath);
            if (index < 0 || !Application.CanStreamedLevelBeLoaded(index))
            {
                _session?.UiSetStatus("No se encontró la escena del menú principal en Build Settings.");
                _pauseMenuVisible = false;
                Render();
                return;
            }
            UnityEngine.SceneManagement.SceneManager.LoadScene(index);
        }

        private VisualElement BuildPanel(string name)
        {
            var panel = new VisualElement();
            panel.name = name;
            panel.style.position = Position.Absolute;
            panel.style.top = 98;
            panel.style.bottom = 40;
            panel.style.paddingLeft = 12;
            panel.style.paddingRight = 12;
            panel.style.paddingTop = 12;
            panel.style.paddingBottom = 12;
            panel.style.backgroundColor = CommonspolyAccessibility.HighContrast ? Color.black : PanelColor;
            panel.style.borderTopLeftRadius = 10;
            panel.style.borderTopRightRadius = 10;
            panel.style.borderBottomLeftRadius = 10;
            panel.style.borderBottomRightRadius = 10;
            panel.style.overflow = Overflow.Hidden;

            if (_compactLayout)
            {
                panel.style.left = 12;
                panel.style.right = 12;
                panel.style.width = StyleKeyword.Auto;
                panel.style.bottom = 70;
            }
            else if (name == "COMMUNITY_PANEL")
            {
                panel.style.left = 12;
                panel.style.width = new Length(25, LengthUnit.Percent);
                panel.style.maxWidth = 370;
                panel.style.minWidth = 285;
            }
            else
            {
                panel.style.right = 12;
                panel.style.width = new Length(28, LengthUnit.Percent);
                panel.style.maxWidth = 410;
                panel.style.minWidth = 310;
            }

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.name = name + "_SCROLL";
            scroll.style.flexGrow = 1;
            panel.Add(scroll);
            return panel;
        }

        private static VisualElement GetScrollContent(VisualElement panel)
        {
            return panel[0] is ScrollView scroll ? scroll.contentContainer : panel;
        }

        private void BuildEnvironmentalContents(VisualElement content, GameState state)
        {
            if (content == null || state == null) return;
            var card = MakeCard();
            card.Add(MakeLabel(L("hud.environment.title", "CLIMA Y CRISIS"), 11, true, AccentColor));

            if (state.ActiveCrisis != null)
            {
                var crisis = state.ActiveCrisis;
                card.Add(MakeLabel(CommonspolyLocalization.Format(
                    "hud.environment.crisis",
                    "CRISIS · {0} · {1} turnos restantes",
                    CommonspolyEnvironmentalText.CrisisTitle(crisis),
                    crisis.TurnsRemaining), 12, true, TextColor));
                card.Add(MakeLabel(CommonspolyEnvironmentalText.CrisisDescription(crisis),
                    10, false, MutedColor));
            }

            if (state.ActiveWeatherEvent != null)
            {
                var weatherEvent = state.ActiveWeatherEvent;
                card.Add(MakeLabel(CommonspolyLocalization.Format(
                    "hud.environment.weather",
                    "EVENTO CLIMÁTICO · {0} · {1} turnos restantes",
                    CommonspolyEnvironmentalText.WeatherTitle(weatherEvent),
                    weatherEvent.TurnsRemaining), 12, true, TextColor));
                card.Add(MakeLabel(CommonspolyEnvironmentalText.WeatherDescription(weatherEvent),
                    10, false, MutedColor));
            }

            if (state.ActiveCrisis == null && state.ActiveWeatherEvent == null)
            {
                var weather = WeatherRules.ResolveWeather(state);
                card.Add(MakeLabel(CommonspolyLocalization.Format(
                    "hud.environment.current",
                    "{0} · intensidad {1}",
                    CommonspolyEnvironmentalText.WeatherConditionTitle(weather.Type),
                    weather.Intensity.ToString("0.00", CommonspolyLocalization.CultureInfoForCurrentLocale())),
                    12, true, TextColor));
                card.Add(MakeLabel(CommonspolyEnvironmentalText.WeatherConditionSummary(weather),
                    10, false, MutedColor));
            }

            content.Add(card);
        }

        private void BuildCommunityContents(VisualElement panel, GameState state)
        {
            var content = GetScrollContent(panel);
            content.Add(MakeLabel(L("hud.community", "COMUNIDAD"), 17, true, AccentColor));
            BuildEnvironmentalContents(content, state);

            var active = state.ActivePlayer;
            if (active != null)
            {
                var activeCard = MakeCard();
                activeCard.Add(MakeLabel(L("hud.active_player", "PERSONA ACTIVA"), 10, true, AccentColor));
                activeCard.Add(MakeLabel(active.Name + " · " + GetEnumLabel("hud.controller.value.", active.Controller.ToString()), 15, true, TextColor));
                var activeLocation = CommonspolyLocalization.Format("hud.player.tile", "Casilla {0}", active.Position);
                if (active.InAgora)
                    activeLocation += " · " + L("hud.agora", "Ágora");
                if (active.IsDetained)
                    activeLocation += " · " + CommonspolyLocalization.Format("hud.player.detained.rounds",
                        "Detenida ({0} turnos)", active.DetentionRoundsLeft);
                activeCard.Add(MakeLabel(activeLocation, 11, false, MutedColor));
                var statRow = new VisualElement();
                statRow.style.flexDirection = FlexDirection.Row;
                statRow.style.justifyContent = Justify.SpaceBetween;
                statRow.Add(MakeMetric(L("hud.wellbeing", "BIENESTAR"), active.Wellness.ToString()));
                statRow.Add(MakeMetric(L("hud.legitimacy", "LEGITIMIDAD"), active.Legitimacy.ToString()));
                statRow.Add(MakeMetric(L("hud.reputation", "REPUTACIÓN"), active.NeighborhoodReputation.ToString()));
                activeCard.Add(statRow);
                activeCard.Add(MakeLabel(CommonspolyLocalization.Format("hud.player.stats",
                    "Cuidados {0} · Ocupación {1} · Compartir {2} · Regeneración {3}",
                    active.Care, active.Occupy, active.Share, active.Regenerate), 10, false, MutedColor));
                var biography = CommonspolyCharacterText.Biography(active);
                if (!string.IsNullOrWhiteSpace(biography))
                    activeCard.Add(MakeLabel(biography, 10, false, TextColor));
                var bonusDescription = CommonspolyCharacterText.BonusDescription(active);
                if (!string.IsNullOrWhiteSpace(bonusDescription))
                    activeCard.Add(MakeLabel(bonusDescription, 10, false, MutedColor));
                content.Add(activeCard);
            }

            content.Add(MakeLabel(L("hud.participants", "PARTICIPANTES"), 13, true, TextColor));
            foreach (var player in state.Players)
            {
                var isActive = active != null && player.Id == active.Id;
                var row = MakeCard();
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                var identity = new VisualElement();
                identity.style.flexGrow = 1;
                identity.Add(MakeLabel((isActive ? "▶ " : string.Empty) + player.Name,
                    12, isActive, isActive ? AccentColor : TextColor));
                var participantStatus = player.InAgora
                    ? L("hud.in_agora", "EN ÁGORA")
                    : player.IsDetained
                        ? CommonspolyLocalization.Format("hud.player.detained.status",
                            "DETENIDA · {0} turnos", player.DetentionRoundsLeft)
                        : GetEnumLabel("hud.controller.value.", player.Controller.ToString());
                identity.Add(MakeLabel(participantStatus, 9, false, MutedColor));
                var bonusTitle = CommonspolyCharacterText.BonusTitle(player);
                var bonusSummary = CommonspolyCharacterText.BonusShortLabel(player);
                if (!string.IsNullOrWhiteSpace(bonusTitle))
                    identity.Add(MakeLabel(bonusTitle + " · " + bonusSummary, 9, false, MutedColor));
                row.Add(identity);
                row.Add(MakeLabel(L("hud.metric.wellbeing.short", "B") + " " + player.Wellness + "   " + L("hud.metric.legitimacy.short", "L") + " " + player.Legitimacy +
                    "   " + L("hud.metric.reputation.short", "R") + " " + player.NeighborhoodReputation, 10, true, TextColor));
                content.Add(row);
            }

            var resources = state.Tiles.Where(t =>
                t.Category == TileCategory.Resource || t.Category == TileCategory.AgoraEntry).ToList();
            var privateCount = resources.Count(t => t.State == GoodState.Private);
            var publicCount = resources.Count(t => t.State == GoodState.Public);
            var commonCount = resources.Count(t => t.State == GoodState.Common);
            content.Add(MakeLabel(L("hud.goods_commoning", "BIENES Y COMUNALIZACIÓN"), 13, true, TextColor));
            content.Add(MakeLabel(CommonspolyLocalization.Format("hud.resources.counts",
                "Privados {0} · Públicos {1} · Comunes {2}", privateCount, publicCount, commonCount),
                11, false, MutedColor));
            content.Add(MakeProgress(L("hud.commoning", "Comunalización"),
                resources.Count == 0 ? 1f : (float)commonCount / resources.Count,
                (resources.Count == 0 ? 100f : 100f * commonCount / resources.Count).ToString("0") + "%"));

            var totalLegitimacy = state.Players.Sum(p => p.Legitimacy);
            var targetLegitimacy = Mathf.Max(1, state.Players.Count * 10);
            content.Add(MakeProgress(L("hud.collective_legitimacy", "Legitimidad colectiva"),
                Mathf.Clamp01((float)totalLegitimacy / targetLegitimacy),
                totalLegitimacy + " / " + targetLegitimacy));

            if (state.Speculators != null && state.Speculators.Count > 0)
            {
                content.Add(MakeLabel(L("hud.speculators", "ESPECULADORES"), 13, true, TextColor));
                foreach (var speculator in state.Speculators)
                    content.Add(MakeLabel(CommonspolyLocalization.Format("hud.speculator.position",
                        "{0} · casilla {1}", speculator.Name, speculator.Position),
                        11, false, MutedColor));
            }

            if (state.NeighborhoodDecision != null)
            {
                var decisionKey = "decision." + state.NeighborhoodDecision.I18nKey;
                content.Add(MakeLabel(L(decisionKey + ".title", state.NeighborhoodDecision.Title),
                    13, true, AccentColor));
                var decisionDescription = L(decisionKey + ".description", state.NeighborhoodDecision.Description);
                if (!string.IsNullOrWhiteSpace(decisionDescription))
                    content.Add(MakeLabel(decisionDescription, 10, false, MutedColor));
                var ratio = state.NeighborhoodDecision.TrustAccumulated /
                            Math.Max(0.01, state.NeighborhoodDecision.RequiredTrust);
                var trustValue = state.NeighborhoodDecision.TrustAccumulated.ToString("0.00",
                    CommonspolyLocalization.CultureInfoForCurrentLocale());
                var requiredTrust = state.NeighborhoodDecision.RequiredTrust.ToString("0.0",
                    CommonspolyLocalization.CultureInfoForCurrentLocale());
                content.Add(MakeProgress(L("hud.neighborhood_quorum", "Quórum vecinal"), (float)ratio,
                    CommonspolyLocalization.Format("hud.neighborhood.quorum.values", "{0} / {1}",
                        trustValue, requiredTrust)));
                content.Add(MakeLabel(CommonspolyLocalization.Format("hud.neighborhood.votes_cast",
                    "Votos emitidos: {0}", state.NeighborhoodDecision.VotesCast.Count),
                    10, false, MutedColor));
            }
        }

        private void BuildActionContents(VisualElement panel, GameState state)
        {
            var content = GetScrollContent(panel);
            content.Add(MakeLabel(L("hud.decision_center", "CENTRO DE DECISIONES"), 17, true, AccentColor));
            content.Add(MakeLabel(GetDecisionHeading(state), 15, true, TextColor));
            var localizedStatus = CommonspolySessionStatusText.Localize(
                _session.StatusMessageKey, _session.StatusMessageArguments, _session.StatusMessage);
            foreach (var notice in _session.StatusAdditionalMessages)
            {
                var noticeText = CommonspolySessionStatusText.LocalizeNotice(notice);
                if (!string.IsNullOrWhiteSpace(noticeText))
                    localizedStatus += "\n" + noticeText;
            }
            content.Add(MakeCardWithText(localizedStatus));
            var choice = _session.PendingChoiceName;

            if (state.Phase == GamePhase.GlobalCard)
            {
                var card = CardCatalog.GlobalCards.Find(c => c.Id == state.CurrentGlobalCardId);
                if (card != null)
                    content.Add(MakeCardWithText(
                        CommonspolyLocalization.CardText(card.Id, "title", card.Title),
                        CommonspolyLocalization.CardText(card.Id, "description", card.Description)));
                content.Add(MakeButton(L("action.apply_global_card", "APLICAR CARTA GLOBAL"),
                    _session.UiAcknowledgeGlobalCard, true));
            }
            else if (choice == "NeighborhoodVote")
            {
                content.Add(MakeCardWithText(L("action.neighborhood_vote", "CONSULTA VECINAL"),
                    L("action.neighborhood_vote.description", "Tu reputación determina el peso y la confianza de este voto.")));
                content.Add(MakeButton(L("action.cast_vote", "EMITIR VOTO"), _session.UiResolveNeighborhoodVote, true));
            }
            else if (choice == "Resource")
            {
                content.Add(MakeCardWithText(L("action.resource_decision", "DECISIÓN SOBRE EL BIEN"),
                    L("action.resource_decision.description", "Elegí si avanzar con la desprivatización y comunalización del recurso.")));
                content.Add(MakeButton(L("action.commonize", "DESPRIVATIZAR / COMUNALIZAR"),
                    () => _session.UiResolveResourceDecision(true), true));
                content.Add(MakeButton(L("action.pass", "PASAR"),
                    () => _session.UiResolveResourceDecision(false), false));
            }
            else if (choice == "Situation")
            {
                var card = CardCatalog.SituationCards.Find(c => c.Id == state.CurrentSituationCardId);
                if (card != null)
                    content.Add(MakeCardWithText(
                        CommonspolyLocalization.CardText(card.Id, "title", card.Title),
                        CommonspolyLocalization.CardText(card.Id, "description", card.Description),
                        CommonspolyLocalization.CardText(card.Id, "impact", card.ImpactText)));
                content.Add(MakeButton(L("action.resolve_situation", "RESOLVER SITUACIÓN"),
                    _session.UiResolveSituationCard, true));
            }
            else if (choice == "Bureaucracy")
            {
                content.Add(MakeCardWithText(L("action.bureaucracy", "BUROCRACIA"),
                    L("action.bureaucracy.description", "Elegí un bien privado para aplicar la acción.")));
                foreach (var tile in state.Tiles.Where(t =>
                    (t.Category == TileCategory.Resource || t.Category == TileCategory.AgoraEntry) &&
                    t.State == GoodState.Private))
                {
                    var tileId = tile.Id;
                    content.Add(MakeButton(CommonspolyLocalization.Format("action.bureaucracy.target",
                        "{0} · #{1}", CommonspolyBoardText.Name(tile), tile.Id),
                        () => _session.UiResolveBureaucracy(tileId), false));
                    content.Add(MakeLabel(CommonspolyBoardText.Description(tile), 9, false, MutedColor));
                }
                content.Add(MakeButton(L("action.pass", "PASAR"), _session.UiPassOptionalDecision, false));
            }
            else if (choice == "Crowdfunding")
            {
                content.Add(MakeCardWithText(L("action.crowdfunding", "CROWDFUNDING"),
                    L("action.crowdfunding.description", "Elegí a quién apoyar y definí el aporte de Bienestar.")));
                var amountRow = new VisualElement();
                amountRow.style.flexDirection = FlexDirection.Row;
                amountRow.Add(MakeLabel(L("action.contribution", "APORTE"), 10, true, MutedColor));
                for (var amount = 1; amount <= 3; amount++)
                {
                    var selectedAmount = amount;
                    amountRow.Add(MakeButton(amount.ToString(),
                        () => _session.UiSetDonationAmount(selectedAmount),
                        _session.DonationAmount == amount));
                }
                content.Add(amountRow);

                foreach (var player in state.Players.Where(p =>
                    state.ActivePlayer != null && p.Id != state.ActivePlayer.Id))
                {
                    var recipientId = player.Id;
                    content.Add(MakeButton(CommonspolyLocalization.Format("action.crowdfunding.target",
                        "{0} · Bienestar {1}", player.Name, player.Wellness),
                        () => _session.UiResolveCrowdfunding(recipientId), false));
                }
                content.Add(MakeButton(L("action.pass", "PASAR"), _session.UiPassOptionalDecision, false));
            }
            else if (choice == "Tragedy")
            {
                var candidates = state.Tiles.Where(t =>
                    t.State == GoodState.Common && t.Category != TileCategory.InalienableCommon).ToList();
                var required = _session.TragedySelectionRequiredCount;
                content.Add(MakeCardWithText(L("action.tragedy", "TRAGEDIA DE LOS COMUNES"),
                    CommonspolyLocalization.Format("action.tragedy.progress",
                        "Seleccioná exactamente {0} bienes. Elegidos: {1} / {2}",
                        required, _session.TragedySelectionCount, required)));
                foreach (var tile in candidates)
                {
                    var tileId = tile.Id;
                    var selected = _session.IsTragedyTargetSelected(tileId);
                    content.Add(MakeButton((selected ? "✓  " : "＋  ") + CommonspolyBoardText.Name(tile),
                        () => _session.UiToggleTragedyTarget(tileId, !selected), selected));
                    content.Add(MakeLabel(CommonspolyBoardText.Description(tile), 9, false, MutedColor));
                }
                content.Add(MakeButton(L("action.confirm_collective_privatization", "CONFIRMAR PRIVATIZACIÓN COLECTIVA"),
                    _session.UiConfirmTragedy, true,
                    _session.TragedySelectionCount == required));
            }
            else if (choice == "AgoraVote")
            {
                content.Add(MakeCardWithText(L("action.agora_assembly", "ASAMBLEA DEL ÁGORA"),
                    L("action.agora_assembly.description", "¿Qué categoría de bienes querés priorizar para la comunalización?")));
                foreach (GoodType category in Enum.GetValues(typeof(GoodType)))
                {
                    var selectedCategory = category;
                    content.Add(MakeButton(GetEnumLabel("hud.good_type.value.", category.ToString()),
                        () => _session.UiResolveAgoraVote(selectedCategory), false));
                }
            }
            else if (choice == "Rescue")
            {
                content.Add(MakeCardWithText(L("action.solidarity_rescue", "RESCATE SOLIDARIO"),
                    L("action.solidarity_rescue.description", "La comunidad puede liberar a una persona detenida mediante Bienestar.")));
                foreach (var victim in state.Players.Where(p => p.IsDetained))
                    foreach (var rescuer in state.Players.Where(p => p.Id != victim.Id))
                    {
                        var cost = ReputationRules.GetEffectiveBailCostPerRound(
                            victim, rescuer, state.Ruleset) * victim.DetentionRoundsLeft;
                        if (rescuer.Wellness <= cost) continue;
                        var rescuerId = rescuer.Id;
                        var victimId = victim.Id;
                        content.Add(MakeButton(CommonspolyLocalization.Format("action.rescue.target",
                            "{0} rescata a {1} · {2} Bienestar", rescuer.Name, victim.Name, cost),
                            () => _session.UiResolveRescue(rescuerId, victimId), false));
                    }
                content.Add(MakeButton(L("action.skip_rescue", "CONTINUAR SIN RESCATAR"),
                    _session.UiSkipRescue, false));
            }
            else if (_session.IsHumanTurnReady)
            {
                content.Add(MakeCardWithText(L("action.your_turn", "TU TURNO"),
                    L("action.your_turn.description", "Elegí una acción. También podés usar ESPACIO para lanzar el dado.")));
                if (state.ActivePlayer.InAgora)
                    content.Add(MakeButton(L("action.stay_agora", "PERMANECER EN EL ÁGORA"),
                        _session.UiStayInAgora, false));

                if (state.NeighborhoodDecision == null && state.Ruleset == RulesetMode.Expanded)
                    content.Add(MakeButton(L("action.call_neighborhood_referendum", "CONVOCAR REFERÉNDUM VECINAL"),
                        _session.UiTriggerNeighborhoodDecision, false));

                if (state.NeighborhoodDecision != null &&
                    NeighborhoodDecisionRules.IsAtPollingStation(state, state.ActivePlayer) &&
                    !state.NeighborhoodDecision.VotesCast.Contains(state.ActivePlayer.Id))
                    content.Add(MakeButton(L("action.vote_at_polling_station", "VOTAR EN ESTA URNA"),
                        _session.UiVoteAtPollingStation, false));

                content.Add(MakeButton(L("action.roll_dice", "LANZAR DADO"),
                    _session.UiRollActivePlayer, true));
            }
            else
            {
                content.Add(MakeCardWithText(L("action.community_turn", "TURNO DE LA COMUNIDAD"),
                    L("action.community_turn.description", "La partida está procesando una acción de otro participante.")));
            }
        }

        private void BuildMobileTabs()
        {
            _mobileTabs = new VisualElement();
            _mobileTabs.style.position = Position.Absolute;
            _mobileTabs.style.left = 12;
            _mobileTabs.style.right = 12;
            _mobileTabs.style.bottom = 10;
            _mobileTabs.style.height = 48;
            _mobileTabs.style.flexDirection = FlexDirection.Row;
            _mobileTabs.style.backgroundColor = CommonspolyAccessibility.HighContrast ? Color.black : PanelColor;
            _mobileTabs.style.paddingLeft = 4;
            _mobileTabs.style.paddingRight = 4;
            _mobileTabs.style.paddingTop = 4;
            _mobileTabs.style.paddingBottom = 4;
            _mobileTabs.Add(MakeButton(L("hud.community", "COMUNIDAD"),
                () => { _mobileTab = 0; ApplyMobileTab(); CacheNavigableButtons(); }, _mobileTab == 0));
            _mobileTabs.Add(MakeButton(L("hud.decisions", "DECISIONES"),
                () => { _mobileTab = 1; ApplyMobileTab(); CacheNavigableButtons(); }, _mobileTab == 1));
            _root.Add(_mobileTabs);
        }

        private void ApplyMobileTab()
        {
            if (!_compactLayout || _communityPanel == null || _actionPanel == null) return;
            _communityPanel.style.display = _mobileTab == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            _actionPanel.style.display = _mobileTab == 1 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void BuildGameOver(GameState state)
        {
            var overlay = new VisualElement();
            overlay.style.position = Position.Absolute;
            overlay.style.left = new Length(20, LengthUnit.Percent);
            overlay.style.right = new Length(20, LengthUnit.Percent);
            overlay.style.top = new Length(25, LengthUnit.Percent);
            overlay.style.bottom = new Length(25, LengthUnit.Percent);
            overlay.style.backgroundColor = CommonspolyAccessibility.HighContrast ? Color.black : PanelColor;
            overlay.style.paddingLeft = 24;
            overlay.style.paddingRight = 24;
            overlay.style.paddingTop = 24;
            overlay.style.paddingBottom = 24;
            overlay.style.alignItems = Align.Center;
            overlay.style.justifyContent = Justify.Center;
            overlay.Add(MakeLabel("COMMONSPOLY", 24, true, AccentColor));
            overlay.Add(MakeLabel(L("hud.game_over", "PARTIDA FINALIZADA"), 14, true, TextColor));
            overlay.Add(MakeLabel(GetEnumLabel("hud.result.value.", state.Result.ToString()), 22, true, TextColor));
            overlay.Add(MakeLabel(GetLocalizedResultDetails(state), 12, false, MutedColor));
            overlay.Add(MakeButton(L("hud.main_menu", "VOLVER AL MENÚ PRINCIPAL"), ReturnToMainMenu, true));
            _root.Add(overlay);
        }

        private void BuildCameraHint()
        {
            if (_compactLayout) return;
            var hintText = L("hud.controls.desktop",
                "TECLADO · TAB / MAYÚS+TAB: recorrer · ENTER/ESPACIO: activar · ESC: pausa     MANDO · Cruceta: recorrer · A: activar · START: pausa     CÁMARA · Botón derecho: rotar · Botón central: desplazar · Rueda: zoom · INICIO: restablecer");
            var hint = MakeLabel(hintText, 9, false, MutedColor);
            hint.style.position = Position.Absolute;
            hint.style.left = 14;
            hint.style.right = 14;
            hint.style.bottom = _compactLayout ? 64 : 10;
            _root.Add(hint);
        }

        private static VisualElement MakeCard()
        {
            var card = new VisualElement();
            card.style.backgroundColor = CommonspolyAccessibility.HighContrast ? new Color(0.02f, 0.02f, 0.02f, 1f) : CardColor;
            card.style.paddingLeft = 10;
            card.style.paddingRight = 10;
            card.style.paddingTop = 8;
            card.style.paddingBottom = 8;
            card.style.marginTop = 5;
            card.style.marginBottom = 5;
            card.style.borderLeftWidth = 2;
            card.style.borderLeftColor = AccentColor;
            return card;
        }

        private static VisualElement MakeCardWithText(string title, string text)
        {
            var card = MakeCard();
            card.Add(MakeLabel(title, 12, true, AccentColor));
            card.Add(MakeLabel(text, 11, false, TextColor));
            return card;
        }

        private static VisualElement MakeCardWithText(string title, string text, string impact)
        {
            var card = MakeCardWithText(title, text);
            if (!string.IsNullOrEmpty(impact))
            {
                card.Add(MakeLabel(L("hud.impact", "IMPACTO"), 10, true, AccentColor));
                card.Add(MakeLabel(impact, 11, false, TextColor));
            }
            return card;
        }

        private static VisualElement MakeMetric(string label, string value)
        {
            var metric = new VisualElement();
            metric.style.marginRight = 8;
            metric.Add(MakeLabel(label, 9, true, MutedColor));
            metric.Add(MakeLabel(value, 13, true, TextColor));
            return metric;
        }

        private static VisualElement MakeProgress(string label, float value, string valueText)
        {
            var wrapper = new VisualElement();
            wrapper.style.marginTop = 8;
            wrapper.Add(MakeLabel(label + " · " + valueText, 10, true, TextColor));
            var track = new VisualElement();
            track.style.height = 9;
            track.style.marginTop = 4;
            track.style.backgroundColor = new Color(0.13f, 0.18f, 0.19f, 1f);
            track.style.borderTopLeftRadius = 5;
            track.style.borderTopRightRadius = 5;
            track.style.borderBottomLeftRadius = 5;
            track.style.borderBottomRightRadius = 5;
            var fill = new VisualElement();
            fill.style.height = 9;
            fill.style.width = new Length(Mathf.Clamp01(value) * 100f, LengthUnit.Percent);
            fill.style.backgroundColor = AccentColor;
            fill.style.borderTopLeftRadius = 5;
            fill.style.borderTopRightRadius = 5;
            fill.style.borderBottomLeftRadius = 5;
            fill.style.borderBottomRightRadius = 5;
            track.Add(fill);
            wrapper.Add(track);
            return wrapper;
        }

        private void DecreaseTextScale()
        {
            CommonspolyAccessibility.AdjustTextScale(-0.1f);
            Render();
        }

        private void IncreaseTextScale()
        {
            CommonspolyAccessibility.AdjustTextScale(0.1f);
            Render();
        }

        private void ToggleHighContrast()
        {
            CommonspolyAccessibility.ToggleHighContrast();
            Render();
        }

        private static Label MakeLabel(string text, int size, bool bold, Color color)
        {
            var label = new Label(text ?? string.Empty);
            label.style.fontSize = Mathf.RoundToInt(size * CommonspolyAccessibility.TextScale);
            label.style.color = CommonspolyAccessibility.HighContrast ? Color.white : color;
            label.style.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal;
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.marginBottom = 2;
            return label;
        }

        private Button MakeButton(string text, Action callback, bool primary)
        {
            return MakeButton(text, callback, primary, true);
        }

        private Button MakeButton(string text, Action callback, bool primary, bool enabled)
        {
            var button = new Button(callback) { text = text };
            button.name = "CommonspolyAction_" + _nextTabIndex;
            button.tooltip = text;
            button.focusable = true;
            button.tabIndex = _nextTabIndex++;
            button.RegisterCallback<FocusInEvent>(_ =>
            {
                button.style.borderTopWidth = 3;
                button.style.borderRightWidth = 3;
                button.style.borderBottomWidth = 3;
                button.style.borderLeftWidth = 3;
                button.style.borderTopColor = new Color(1f, 0.86f, 0.30f, 1f);
                button.style.borderRightColor = new Color(1f, 0.86f, 0.30f, 1f);
                button.style.borderBottomColor = new Color(1f, 0.86f, 0.30f, 1f);
                button.style.borderLeftColor = new Color(1f, 0.86f, 0.30f, 1f);
            });
            button.RegisterCallback<FocusOutEvent>(_ =>
            {
                button.style.borderTopWidth = 0;
                button.style.borderRightWidth = 0;
                button.style.borderBottomWidth = 0;
                button.style.borderLeftWidth = 0;
            });
            button.style.minHeight = primary ? 40 : 32;
            button.style.marginTop = 4;
            button.style.marginBottom = 4;
            button.style.paddingLeft = 10;
            button.style.paddingRight = 10;
            button.style.whiteSpace = WhiteSpace.Normal;
            button.style.unityFontStyleAndWeight = primary ? FontStyle.Bold : FontStyle.Normal;
            button.style.backgroundColor = CommonspolyAccessibility.HighContrast
                ? (primary ? new Color(1f, 0.88f, 0.20f, 1f) : Color.black)
                : (primary ? AccentColor : new Color(0.12f, 0.17f, 0.18f, 1f));
            button.style.color = CommonspolyAccessibility.HighContrast
                ? (primary ? Color.black : Color.white)
                : (primary ? new Color(0.025f, 0.08f, 0.07f) : TextColor);
            button.style.fontSize = Mathf.RoundToInt(13 * CommonspolyAccessibility.TextScale);
            button.style.borderTopLeftRadius = 6;
            button.style.borderTopRightRadius = 6;
            button.style.borderBottomLeftRadius = 6;
            button.style.borderBottomRightRadius = 6;
            button.SetEnabled(callback != null && enabled);
            return button;
        }

        private static string GetAtmosphereSummary(GameState state)
        {
            if (state.ActiveCrisis != null)
                return CommonspolyLocalization.Format("hud.atmosphere.crisis", "CRISIS · {0} · {1} turnos", CommonspolyEnvironmentalText.CrisisTitle(state.ActiveCrisis), state.ActiveCrisis.TurnsRemaining);
            if (state.ActiveWeatherEvent != null)
                return CommonspolyLocalization.Format("hud.atmosphere.event", "CLIMA · {0} · {1} turnos", CommonspolyEnvironmentalText.WeatherTitle(state.ActiveWeatherEvent), state.ActiveWeatherEvent.TurnsRemaining);

            var weather = WeatherRules.ResolveWeather(state);
            return CommonspolyLocalization.Format("hud.atmosphere.current", "CLIMA · {0} · intensidad {1}",
                CommonspolyEnvironmentalText.WeatherConditionTitle(weather.Type),
                weather.Intensity.ToString("0.00", CommonspolyLocalization.CultureInfoForCurrentLocale()));
        }

        private static string GetAtmosphereDescription(GameState state)
        {
            if (state == null) return string.Empty;
            if (state.ActiveCrisis != null)
                return CommonspolyEnvironmentalText.CrisisDescription(state.ActiveCrisis);
            if (state.ActiveWeatherEvent != null)
                return CommonspolyEnvironmentalText.WeatherDescription(state.ActiveWeatherEvent);
            return CommonspolyEnvironmentalText.WeatherConditionSummary(WeatherRules.ResolveWeather(state));
        }

        private static string GetEnumLabel(string keyPrefix, string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            return L(keyPrefix + value, value);
        }

        private static string GetLocalizedResultDetails(GameState state)
        {
            if (state == null) return string.Empty;
            var resources = state.Tiles.Where(t =>
                t.Category == TileCategory.Resource || t.Category == TileCategory.AgoraEntry).ToList();
            var privateCount = resources.Count(t => t.State == GoodState.Private);
            switch (state.Result)
            {
                case GameResult.Victory:
                    return L("hud.result.details.victory", "¡Victoria Comunitaria Total! Todos los bienes transformables se han convertido en Bienes Comunes.");
                case GameResult.Draw:
                    return L("hud.result.details.draw", "¡Empate social! No quedan bienes privados, aunque aún conviven bienes públicos y comunes.");
                case GameResult.Defeat:
                    return CommonspolyLocalization.Format("hud.result.details.defeat",
                        "Fin de las 20 rondas. Quedan {0} bienes en manos privadas. Los Especuladores han frenado la transformación radical.", privateCount);
                default:
                    return L("hud.result.details.unavailable",
                        "El resultado de la partida no tiene una explicación disponible.");
            }
        }

        private static string GetPhaseLabel(GamePhase phase)
        {
            switch (phase)
            {
                case GamePhase.PlayerTurnReady: return L("hud.phase.player_turn", "TURNO DE PARTICIPANTE");
                case GamePhase.TileActionDecision: return L("hud.phase.tile_decision", "DECISIÓN DE CASILLA");
                case GamePhase.GlobalCard: return L("hud.phase.global_card", "CARTA GLOBAL");
                case GamePhase.RoundTransition: return L("hud.phase.round_transition", "CIERRE DE RONDA");
                case GamePhase.GameOver: return L("hud.phase.game_over", "PARTIDA FINALIZADA");
                default: return GetEnumLabel("hud.phase.value.", phase.ToString()).ToUpperInvariant();
            }
        }

        private string GetDecisionHeading(GameState state)
        {
            if (state.Phase == GamePhase.GlobalCard) return L("hud.decision.global", "Momento colectivo");
            switch (_session.PendingChoiceName)
            {
                case "NeighborhoodVote": return L("hud.decision.neighborhood_vote", "Votación en urna");
                case "Resource": return L("hud.decision.resource", "Transformar un bien");
                case "Situation": return L("hud.decision.situation", "Carta de situación");
                case "Bureaucracy": return L("hud.decision.bureaucracy", "Intervención burocrática");
                case "Crowdfunding": return L("hud.decision.crowdfunding", "Apoyo entre participantes");
                case "Tragedy": return L("hud.decision.tragedy", "Defensa de los comunes");
                case "AgoraVote": return L("hud.decision.agora", "Decisión asamblearia");
                case "Rescue": return L("hud.decision.rescue", "Liberación solidaria");
                default: return state.Phase == GamePhase.PlayerTurnReady
                    ? L("hud.decision.prepare_move", "Preparar movimiento") : GetEnumLabel("hud.phase.value.", state.Phase.ToString());
            }
        }

        private void OnDestroy()
        {
            if (_runtimePanelSettings != null)
            {
                if (Application.isPlaying) Destroy(_runtimePanelSettings);
                else DestroyImmediate(_runtimePanelSettings);
            }
        }
    }
}
