using System;
using System.Collections.Generic;
using Commonspoly.Core.Domain;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Commonspoly.Presentation
{
    /// <summary>Main menu for solo, pass-and-play local matches and the optional online lobby.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class CommonspolyMainMenuView : MonoBehaviour
    {
        public const string MainMenuScenePath = "Assets/Scenes/CommonspolyMainMenu.unity";
        public const string GameplayScenePath = "Assets/Scenes/CommonspolyPrototype.unity";
        public const string OnlineScenePath = "Assets/Scenes/CommonspolyOnline.unity";

        private static readonly string[] PlayerCountChoices = { "2", "3", "4", "5", "6", "7", "8" };

        private UIDocument _document;
        private DropdownField _playerCount;
        private DropdownField _difficulty;
        private Button _soloButton;
        private Button _localButton;
        private Button _onlineButton;
        private Button _resumeButton;
        private Label _resumeStatus;
        private Label _status;
        private bool _persistentStorageReady;
        private string _persistentStorageError;

        public event Action<GameMode> ModeSelected;
        public event Action<string> LaunchRejected;

        public static string ResolveScenePath(GameMode mode)
        {
            switch (mode)
            {
                case GameMode.Solo:
                case GameMode.LocalMultiplayer:
                    return GameplayScenePath;
                case GameMode.OnlineMultiplayer:
                    return OnlineScenePath;
                default:
                    return null;
            }
        }

        public static bool TryResolveBuildIndex(string scenePath, out int buildIndex)
        {
            buildIndex = string.IsNullOrWhiteSpace(scenePath)
                ? -1 : SceneUtility.GetBuildIndexByScenePath(scenePath);
            return buildIndex >= 0 && Application.CanStreamedLevelBeLoaded(buildIndex);
        }

        private void Awake()
        {
            _document = GetComponent<UIDocument>();
#if UNITY_WEBGL && !UNITY_EDITOR
            CommonspolyPersistentStorageBootstrap.EnsureInitialized(
                this, OnPersistentStorageInitialized);
#else
            _persistentStorageReady = true;
#endif
            BuildInterface();
        }

        private void OnPersistentStorageInitialized(string error)
        {
            _persistentStorageReady = true;
            _persistentStorageError = error;
            if (_soloButton != null) _soloButton.SetEnabled(true);
            if (_localButton != null) _localButton.SetEnabled(true);
#if COMMONSPOLY_FIREBASE_UNITY
            if (_onlineButton != null) _onlineButton.SetEnabled(true);
#endif
            RefreshSavedGameResumeState();
        }

        private void OnEnable()
        {
            CommonspolyLocalization.LocaleChanged += OnLocaleChanged;
            if (_document == null) _document = GetComponent<UIDocument>();
            if (_document != null && _document.rootVisualElement.childCount == 0)
                BuildInterface();
        }

        private void OnDisable()
        {
            CommonspolyLocalization.LocaleChanged -= OnLocaleChanged;
        }

        private void OnLocaleChanged()
        {
            BuildInterface();
        }

        private static string L(string key, string fallback)
        {
            return CommonspolyLocalization.Get(key, fallback);
        }

        private void BuildInterface()
        {
            if (_document == null) return;
            VisualElement root = _document.rootVisualElement;
            root.Clear();
            root.style.flexGrow = 1;
            root.style.backgroundColor = CommonspolyAccessibility.HighContrast ? Color.black : new Color(0.035f, 0.055f, 0.065f);
            root.style.justifyContent = Justify.Center;
            root.style.alignItems = Align.Center;
            root.style.paddingLeft = 24;
            root.style.paddingRight = 24;
            root.style.paddingTop = 24;
            root.style.paddingBottom = 24;

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.flexGrow = 1;
            scroll.style.width = new Length(100, LengthUnit.Percent);
            scroll.style.alignItems = Align.Center;
            root.Add(scroll);

            var content = new VisualElement();
            content.style.width = new Length(100, LengthUnit.Percent);
            content.style.maxWidth = 760;
            content.style.alignItems = Align.Stretch;
            scroll.Add(content);

            var language = new DropdownField(
                L("menu.language", "Idioma"), new List<string>(new[] { "Español", "English" }),
                CommonspolyLocalization.CurrentLocale.StartsWith("en", StringComparison.OrdinalIgnoreCase) ? 1 : 0);
            language.style.marginBottom = 10;
            language.style.fontSize = Mathf.RoundToInt(13 * CommonspolyAccessibility.TextScale);
            language.RegisterValueChangedCallback(change =>
            {
                CommonspolyLocalization.SetLocale(change.newValue == "English" ? "en" : "es");
            });
            content.Add(language);

            var accessibility = new VisualElement();
            accessibility.style.flexDirection = FlexDirection.Row;
            accessibility.style.flexWrap = Wrap.Wrap;
            accessibility.style.alignItems = Align.Center;
            accessibility.style.marginBottom = 12;
            accessibility.Add(MakeLabel(L("ui.accessibility", "Accesibilidad"), 13, true, Color.white));
            var smaller = MakeButton("A−", () => { CommonspolyAccessibility.AdjustTextScale(-0.1f); BuildInterface(); }, false);
            smaller.tooltip = L("ui.text_size.decrease", "Reducir tamaño del texto");
            smaller.style.minWidth = 48;
            accessibility.Add(smaller);
            var larger = MakeButton("A+", () => { CommonspolyAccessibility.AdjustTextScale(0.1f); BuildInterface(); }, false);
            larger.tooltip = L("ui.text_size.increase", "Aumentar tamaño del texto");
            larger.style.minWidth = 48;
            accessibility.Add(larger);
            var contrast = MakeButton(CommonspolyAccessibility.HighContrast ? "HC ✓" : "HC",
                () => { CommonspolyAccessibility.ToggleHighContrast(); BuildInterface(); }, false);
            contrast.tooltip = L("ui.high_contrast", "Alto contraste");
            accessibility.Add(contrast);
            content.Add(accessibility);

            var title = MakeLabel("COMMONSPOLY", 42, true, new Color(0.95f, 0.72f, 0.22f));
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            title.style.marginBottom = 4;
            content.Add(title);

            var subtitle = MakeLabel(L("menu.subtitle", "JUGAR EN COMUNIDAD"), 15, true, Color.white);
            subtitle.style.unityTextAlign = TextAnchor.MiddleCenter;
            subtitle.style.marginBottom = 22;
            content.Add(subtitle);

            var resumePanel = MakePanel();
            resumePanel.Add(MakeLabel(L("menu.resume.section", "PARTIDA GUARDADA"), 14, true,
                new Color(0.95f, 0.72f, 0.22f)));
            _resumeButton = MakeButton(L("menu.resume.button", "CONTINUAR PARTIDA"),
                ResumeSavedGame, true);
            _resumeButton.SetEnabled(false);
            resumePanel.Add(_resumeButton);
            _resumeStatus = MakeLabel(L("menu.resume.none", "No hay una partida local guardada."),
                12, false, new Color(0.68f, 0.75f, 0.78f));
            resumePanel.Add(_resumeStatus);
            content.Add(resumePanel);
            RefreshSavedGameResumeState();

            var setup = MakePanel();
            setup.Add(MakeLabel(L("menu.setup", "CONFIGURACIÓN DE PARTIDA"), 14, true,
                new Color(0.95f, 0.72f, 0.22f)));
            _playerCount = new DropdownField(
                L("menu.players", "Participantes locales"), new List<string>(PlayerCountChoices), 2);
            _playerCount.tooltip = L("menu.players.tooltip", "Cantidad de personajes que participan en la partida local.");
            _playerCount.style.fontSize = Mathf.RoundToInt(13 * CommonspolyAccessibility.TextScale);
            setup.Add(_playerCount);
            _difficulty = new DropdownField(
                L("menu.difficulty", "Dificultad"), new List<string> { L("menu.difficulty.value.transition", "En transición"), L("menu.difficulty.value.commonland", "Comúnlandia"), L("menu.difficulty.value.madmax", "Mad Max") }, 0);
            _difficulty.style.fontSize = Mathf.RoundToInt(13 * CommonspolyAccessibility.TextScale);
            setup.Add(_difficulty);
            content.Add(setup);

            var modes = MakePanel();
            modes.Add(MakeLabel(L("menu.choose_mode", "ELEGÍ CÓMO JUGAR"), 14, true,
                new Color(0.95f, 0.72f, 0.22f)));
            _soloButton = MakeButton(L("menu.solo", "JUGAR SOLO"), StartSolo, true);
            _soloButton.SetEnabled(_persistentStorageReady);
            modes.Add(_soloButton);
            modes.Add(MakeLabel(
                L("menu.solo.description", "Una persona juega junto a participantes controlados por la IA."),
                12, false, new Color(0.68f, 0.75f, 0.78f)));

            _localButton = MakeButton(L("menu.local", "MULTIJUGADOR LOCAL"), StartLocal, false);
            _localButton.SetEnabled(_persistentStorageReady);
            modes.Add(_localButton);
            modes.Add(MakeLabel(
                L("menu.local.description", "De 2 a 8 participantes en el mismo dispositivo, por turnos."),
                12, false, new Color(0.68f, 0.75f, 0.78f)));

            _onlineButton = MakeButton(L("menu.online", "MULTIJUGADOR ONLINE"), OpenOnline, false);
            _onlineButton.SetEnabled(_persistentStorageReady);
#if !COMMONSPOLY_FIREBASE_UNITY
            _onlineButton.SetEnabled(false);
#endif
            modes.Add(_onlineButton);
#if COMMONSPOLY_FIREBASE_UNITY
            modes.Add(MakeLabel(
                L("menu.online.firebase", "Vestíbulo online · requiere proyecto Firebase configurado y cuentas verificadas."),
                12, false, new Color(0.68f, 0.75f, 0.78f)));
#else
            modes.Add(MakeLabel(
                L("menu.online.unavailable", "Online todavía no disponible en esta compilación: falta integrar Firebase App, Auth y Firestore."),
                12, false, new Color(0.88f, 0.72f, 0.50f)));
#endif
            content.Add(modes);

            _status = MakeLabel(L("menu.status", "Elegí una modalidad para comenzar."), 13, true,
                new Color(0.55f, 0.86f, 0.67f));
            _status.style.marginTop = 12;
            _status.style.unityTextAlign = TextAnchor.MiddleCenter;
            content.Add(_status);
        }

        private void RefreshSavedGameResumeState()
        {
            if (_resumeButton == null || _resumeStatus == null) return;
            _resumeButton.SetEnabled(false);

            if (!_persistentStorageReady)
            {
                _resumeStatus.text = L(
                    "menu.resume.loading", "Recuperando partidas guardadas del navegador…");
                return;
            }

            if (!string.IsNullOrEmpty(_persistentStorageError))
            {
                _resumeStatus.text = CommonspolyLocalization.Format(
                    "menu.resume.storage_error",
                    "No se pudo acceder al almacenamiento del navegador: {0}",
                    _persistentStorageError);
                return;
            }

            if (!CommonspolyLocalSaveStore.HasSave)
            {
                _resumeStatus.text = L("menu.resume.none", "No hay una partida local guardada.");
                return;
            }

            GameState savedState;
            string error;
            // Inspecting the file is not an automatic resume: the explicit menu action
            // is allowed to load a save whose auto-resume preference is disabled.
            if (!CommonspolyLocalSaveStore.TryLoad(out savedState, out error, true))
            {
                _resumeStatus.text = CommonspolyLocalization.Format(
                    "menu.resume.unavailable",
                    "No se puede reanudar la partida: {0}", error ?? "SAVE_RESTORE_REJECTED");
                return;
            }

            if (!CommonspolyGameLaunchConfiguration.CanResumeSavedGame(savedState, out error))
            {
                _resumeStatus.text = CommonspolyLocalization.Format(
                    "menu.resume.unavailable",
                    "No se puede reanudar la partida: {0}", error ?? "SAVE_RESTORE_REJECTED");
                return;
            }

            string modeLabel = savedState.Mode == GameMode.Solo
                ? L("menu.resume.mode.solo", "Partida individual")
                : L("menu.resume.mode.local", "Partida multijugador local");
            _resumeStatus.text = CommonspolyLocalization.Format(
                "menu.resume.available", "{0} · Ronda {1} · {2} participantes.",
                modeLabel, savedState.Round, savedState.Players.Count);
            _resumeButton.SetEnabled(true);
        }

        private void ResumeSavedGame()
        {
            GameState savedState;
            string error;
            if (!CommonspolyLocalSaveStore.TryLoad(out savedState, out error, true))
            {
                RejectLaunch(error ?? "SAVE_RESTORE_REJECTED");
                RefreshSavedGameResumeState();
                return;
            }

            if (!CommonspolyGameLaunchConfiguration.TryQueueResume(savedState, out error))
            {
                RejectLaunch(error ?? "SAVE_RESTORE_REJECTED");
                RefreshSavedGameResumeState();
                return;
            }

            if (_status != null)
                _status.text = CommonspolyLocalization.Format(
                    "menu.resume.start", "Reanudando la partida guardada · ronda {0}…",
                    savedState.Round);

            string scenePath = ResolveScenePath(savedState.Mode);
            int sceneBuildIndex;
            if (!TryResolveBuildIndex(scenePath, out sceneBuildIndex))
            {
                CommonspolyGameLaunchConfiguration.Clear();
                RejectLaunch("GAMEPLAY_SCENE_NOT_IN_BUILD_SETTINGS");
                return;
            }

            ModeSelected?.Invoke(savedState.Mode);
            SceneManager.LoadScene(sceneBuildIndex);
        }

        private void StartSolo() { StartLocalMode(GameMode.Solo, 4, 1); }

        private void StartLocal()
        {
            int count;
            if (!int.TryParse(_playerCount.value, out count))
            {
                RejectLaunch("PLAYER_COUNT_INVALID");
                return;
            }
            StartLocalMode(GameMode.LocalMultiplayer, count, count);
        }

        private void StartLocalMode(GameMode mode, int players, int humans)
        {
            string rejection;
            if (!CommonspolyGameLaunchConfiguration.TryQueue(
                mode, players, humans, ResolveDifficulty(_difficulty.value), out rejection))
            {
                RejectLaunch(rejection);
                return;
            }

            string targetScene = ResolveScenePath(mode);
            int sceneBuildIndex = SceneUtility.GetBuildIndexByScenePath(targetScene);
            if (sceneBuildIndex < 0 || !Application.CanStreamedLevelBeLoaded(sceneBuildIndex))
            {
                CommonspolyGameLaunchConfiguration.Clear();
                RejectLaunch("GAMEPLAY_SCENE_NOT_IN_BUILD_SETTINGS");
                return;
            }

            _status.text = mode == GameMode.Solo
                ? L("menu.start.solo", "Preparando partida individual…")
                : CommonspolyLocalization.Format("menu.start.local", "Preparando partida local para {0} participantes…", players);
            ModeSelected?.Invoke(mode);
            SceneManager.LoadScene(sceneBuildIndex);
        }

        private void OpenOnline()
        {
#if COMMONSPOLY_FIREBASE_UNITY
            CommonspolyGameLaunchConfiguration.Clear();
            int sceneBuildIndex = SceneUtility.GetBuildIndexByScenePath(OnlineScenePath);
            if (sceneBuildIndex < 0 || !Application.CanStreamedLevelBeLoaded(sceneBuildIndex))
            {
                RejectLaunch("ONLINE_SCENE_NOT_IN_BUILD_SETTINGS");
                return;
            }
            _status.text = L("menu.start.online", "Abriendo el vestíbulo online…");
            ModeSelected?.Invoke(GameMode.OnlineMultiplayer);
            SceneManager.LoadScene(sceneBuildIndex);
#else
            RejectLaunch("ONLINE_REQUIRES_FIREBASE_UNITY_CONFIGURATION");
#endif
        }

        private void RejectLaunch(string reason)
        {
            string safeReason = string.IsNullOrWhiteSpace(reason)
                ? "GAME_LAUNCH_REJECTED" : reason;
            if (_status != null) _status.text = L("menu.error", "No se pudo iniciar: ") + safeReason;
            LaunchRejected?.Invoke(safeReason);
        }

        private static DifficultyLevel ResolveDifficulty(string value)
        {
            if (value == "Comúnlandia" || value == "Commonland") return DifficultyLevel.Comunlandia;
            if (value == "Mad Max") return DifficultyLevel.MadMax;
            return DifficultyLevel.InTransition;
        }

        private static VisualElement MakePanel()
        {
            var panel = new VisualElement();
            panel.style.paddingLeft = 18;
            panel.style.paddingRight = 18;
            panel.style.paddingTop = 16;
            panel.style.paddingBottom = 16;
            panel.style.marginBottom = 12;
            panel.style.backgroundColor = CommonspolyAccessibility.HighContrast ? Color.black : new Color(0.085f, 0.12f, 0.13f);
            panel.style.borderTopLeftRadius = 10;
            panel.style.borderTopRightRadius = 10;
            panel.style.borderBottomLeftRadius = 10;
            panel.style.borderBottomRightRadius = 10;
            return panel;
        }

        private static Label MakeLabel(string value, int size, bool bold, Color color)
        {
            var label = new Label(value);
            label.style.fontSize = Mathf.RoundToInt(size * CommonspolyAccessibility.TextScale);
            label.style.color = CommonspolyAccessibility.HighContrast ? Color.white : color;
            label.style.marginBottom = 6;
            label.style.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal;
            return label;
        }

        private static Button MakeButton(string title, Action callback, bool primary)
        {
            var button = new Button(callback) { text = title };
            button.style.minHeight = 48;
            button.focusable = true;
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
            button.style.marginTop = 8;
            button.style.marginBottom = 8;
            button.style.paddingLeft = 16;
            button.style.paddingRight = 16;
            button.style.backgroundColor = CommonspolyAccessibility.HighContrast
                ? (primary ? new Color(1f, 0.88f, 0.20f, 1f) : Color.black)
                : (primary ? new Color(0.72f, 0.48f, 0.12f) : new Color(0.17f, 0.25f, 0.27f));
            button.style.color = CommonspolyAccessibility.HighContrast && primary ? Color.black : Color.white;
            button.style.fontSize = Mathf.RoundToInt(14 * CommonspolyAccessibility.TextScale);
            button.style.unityFontStyleAndWeight = FontStyle.Bold;
            return button;
        }
    }
}
