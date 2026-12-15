using System;
using System.Collections.Generic;
using Commonspoly.Core.Networking;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Commonspoly.Presentation
{
    /// <summary>
    /// Runtime UI Toolkit lobby. Inject an authenticated room transport before
    /// showing the document. The transport owns authentication and backend writes;
    /// this view only collects player intent and renders authoritative room data.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class CommonspolyOnlineLobbyView : MonoBehaviour
    {
        [SerializeField] private string defaultCharacterId = "carolina";
        [SerializeField] private string defaultDifficulty = "EN_TRANSICION";
        [SerializeField] private bool createPublicRooms = true;
        [SerializeField] private CommonspolyNetworkGameBridge networkGameBridge;

        private UIDocument _document;
        private ICommonspolyRoomTransport _transport;
        private CommonspolyAuthenticatedRoomTransport _authenticatedTransport;
        private CommonspolyNetworkSession _networkSession;
        private TextField _emailField;
        private TextField _passwordField;
        private TextField _aliasField;
        private TextField _roomCodeField;
        private DropdownField _characterField;
        private DropdownField _difficultyField;
        private Toggle _publicToggle;
        private Label _status;
        private VisualElement _roomList;
        private VisualElement _memberList;
        private Label _roomCodeLabel;
        private Button _createButton;
        private Button _joinButton;
        private Button _refreshButton;
        private Button _readyButton;
        private Button _leaveButton;
        private Button _launchButton;
        private string _selectedCharacterId;
        private NetworkRoomDescriptor _currentRoom;
        private bool _ready;

        private static readonly string[] CharacterIds =
        {
            "carolina", "chelsea", "matsuko", "moha", "prafulla", "temple", "whina", "yayo"
        };

        private static readonly string[] CharacterNames =
        {
            "Carolina", "Chelsea", "Matsuko", "Moha", "Prafulla", "Temple", "Whina", "Yayo"
        };

        public event Action<NetworkRoomDescriptor> RoomDescriptorChanged;
        public event Action<string> LobbyError;

        public void Configure(ICommonspolyRoomTransport transport)
        {
            Configure(transport, null, networkGameBridge);
        }

        public void Configure(
            ICommonspolyRoomTransport transport,
            CommonspolyNetworkSession networkSession,
            CommonspolyNetworkGameBridge gameBridge)
        {
            if (_transport != null)
            {
                _transport.ConnectionStateChanged -= OnConnectionStateChanged;
                _transport.RoomDescriptorReceived -= OnRoomDescriptorReceived;
            }

            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _authenticatedTransport = transport as CommonspolyAuthenticatedRoomTransport;
            _networkSession = networkSession;
            if (networkGameBridge != null)
                networkGameBridge.ActionRejected -= OnBridgeActionRejected;
            if (gameBridge != null) networkGameBridge = gameBridge;
            if (networkGameBridge != null)
                networkGameBridge.ActionRejected += OnBridgeActionRejected;
            _transport.ConnectionStateChanged += OnConnectionStateChanged;
            _transport.RoomDescriptorReceived += OnRoomDescriptorReceived;
            SetStatus(L("lobby.connect_prompt", "Conectá tu cuenta para entrar al vestíbulo."));
            RefreshButtonStates();
        }

        private void Awake()
        {
            _document = GetComponent<UIDocument>();
            BuildInterface();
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

        private static string L(string key, string fallback)
        {
            return CommonspolyLocalization.Get(key, fallback);
        }

        private void OnLocaleChanged()
        {
            string email = _emailField == null ? string.Empty : _emailField.value;
            string password = _passwordField == null ? string.Empty : _passwordField.value;
            string alias = _aliasField == null ? "Participante" : _aliasField.value;
            string roomCode = _roomCodeField == null ? string.Empty : _roomCodeField.value;
            string characterId = _selectedCharacterId;
            string difficulty = _difficultyField == null ? defaultDifficulty : DifficultyValue(_difficultyField.value);
            bool isPublic = _publicToggle == null ? createPublicRooms : _publicToggle.value;

            BuildInterface();
            _emailField.value = email;
            _passwordField.value = password;
            _aliasField.value = alias;
            _roomCodeField.value = roomCode;
            int characterIndex = Array.IndexOf(CharacterIds, characterId);
            if (characterIndex >= 0) _characterField.index = characterIndex;
            _difficultyField.index = difficulty == "COMUNLANDIA" ? 1 :
                difficulty == "MAD_MAX" ? 2 : 0;
            _publicToggle.value = isPublic;
            _selectedCharacterId = characterIndex >= 0 ? characterId : _selectedCharacterId;
            if (_currentRoom != null) RenderRoom(_currentRoom);
        }

        private void OnDestroy()
        {
            if (_transport != null)
            {
                _transport.ConnectionStateChanged -= OnConnectionStateChanged;
                _transport.RoomDescriptorReceived -= OnRoomDescriptorReceived;
            }
            if (networkGameBridge != null)
                networkGameBridge.ActionRejected -= OnBridgeActionRejected;
        }

        private void BuildInterface()
        {
            if (_document == null) return;
            VisualElement root = _document.rootVisualElement;
            root.Clear();
            root.style.flexGrow = 1;
            root.style.backgroundColor = CommonspolyAccessibility.HighContrast ? Color.black : new Color(0.055f, 0.075f, 0.09f);
            root.style.paddingLeft = 22;
            root.style.paddingRight = 22;
            root.style.paddingTop = 18;
            root.style.paddingBottom = 18;

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.flexGrow = 1;
            root.Add(scroll);

            var header = new VisualElement();
            header.style.marginBottom = 16;
            header.Add(MakeLabel("COMMONSPOLY", 30, true, new Color(0.95f, 0.72f, 0.22f)));
            header.Add(MakeLabel(L("lobby.title", "VESTÍBULO ONLINE · JUGAR EN COMUNIDAD"), 12, true, Color.white));
            header.Add(MakeLabel(L("lobby.description", "Creá una sala, compartí el código o sumate a una partida pública."), 13, false, new Color(0.68f, 0.75f, 0.78f)));
            scroll.Add(header);

            var account = MakePanel();
            account.Add(MakeLabel(L("lobby.account", "CUENTA"), 15, true, new Color(0.95f, 0.72f, 0.22f)));
            _emailField = new TextField(L("lobby.email", "Correo electrónico"));
            _emailField.value = string.Empty;
            _emailField.style.fontSize = Mathf.RoundToInt(13 * CommonspolyAccessibility.TextScale);
            account.Add(_emailField);
            _passwordField = new TextField(L("lobby.password", "Contraseña")) { isPasswordField = true };
            _passwordField.style.fontSize = Mathf.RoundToInt(13 * CommonspolyAccessibility.TextScale);
            account.Add(_passwordField);
            account.Add(MakeLabel(L("lobby.verified", "Se requiere una cuenta con correo verificado."), 11, false,
                new Color(0.68f, 0.75f, 0.78f)));

            account.Add(MakeLabel(L("lobby.participant", "TU PARTICIPANTE"), 15, true, new Color(0.95f, 0.72f, 0.22f)));
            _aliasField = new TextField(L("lobby.alias", "Alias"));
            _aliasField.value = "Participante";
            _aliasField.style.fontSize = Mathf.RoundToInt(13 * CommonspolyAccessibility.TextScale);
            account.Add(_aliasField);

            _characterField = new DropdownField(L("lobby.character", "Personaje"), new List<string>(CharacterNames), 0);
            int defaultIndex = Array.IndexOf(CharacterIds, defaultCharacterId);
            _characterField.index = Mathf.Max(0, defaultIndex);
            _selectedCharacterId = CharacterIds[_characterField.index];
            _characterField.RegisterValueChangedCallback(evt =>
            {
                int index = Array.IndexOf(CharacterNames, evt.newValue);
                if (index < 0) return;
                _selectedCharacterId = CharacterIds[index];

                if (_currentRoom != null && _currentRoom.Status == NetworkRoomStatus.Waiting &&
                    _networkSession != null)
                {
                    string rejection;
                    if (!_networkSession.TryUpdateMemberSelection(
                        _selectedCharacterId, _ready, out rejection))
                        ReportError(rejection ?? "CHARACTER_SELECTION_REJECTED");
                    else
                        SetStatus(L("lobby.status.character", "Selección de personaje enviada; esperando confirmación de la sala."));
                }
            });
            _characterField.style.fontSize = Mathf.RoundToInt(13 * CommonspolyAccessibility.TextScale);
            account.Add(_characterField);

            _difficultyField = new DropdownField(L("lobby.difficulty", "Dificultad"),
                new List<string> { L("menu.difficulty.value.transition", "En transición"), L("menu.difficulty.value.commonland", "Comúnlandia"), L("menu.difficulty.value.madmax", "Mad Max") }, 0);
            _difficultyField.index = defaultDifficulty == "COMUNLANDIA" ? 1 :
                defaultDifficulty == "MAD_MAX" ? 2 : 0;
            _difficultyField.style.fontSize = Mathf.RoundToInt(13 * CommonspolyAccessibility.TextScale);
            account.Add(_difficultyField);
            _publicToggle = new Toggle(L("lobby.public", "Publicar sala en el listado")) { value = createPublicRooms };
            account.Add(_publicToggle);

            var connect = MakeButton(L("lobby.login", "INICIAR SESIÓN"), () =>
            {
                if (_authenticatedTransport == null)
                {
                    SetStatus(L("lobby.status.transport_missing", "Falta configurar el transporte autenticado."));
                    return;
                }
                try
                {
                    _authenticatedTransport.ConnectWithCredentials(
                        _emailField.value, _passwordField.value);
                    _passwordField.value = string.Empty;
                    SetStatus(L("lobby.status.authenticating", "Autenticando y verificando el correo…"));
                }
                catch (Exception ex) { ReportError(ex.Message); }
            }, true);
            account.Add(connect);
            scroll.Add(account);

            var actions = new VisualElement();
            actions.style.flexDirection = FlexDirection.Row;
            actions.style.flexWrap = Wrap.Wrap;
            actions.style.marginTop = 12;
            actions.style.marginBottom = 12;

            _createButton = MakeButton(L("lobby.create", "CREAR SALA"), CreateRoom, true);
            actions.Add(_createButton);

            var joinPanel = MakePanel();
            joinPanel.style.flexGrow = 1;
            joinPanel.style.minWidth = 240;
            joinPanel.Add(MakeLabel(L("lobby.join.title", "UNIRSE CON CÓDIGO"), 14, true, Color.white));
            _roomCodeField = new TextField(L("lobby.code", "Código de 6 caracteres"));
            _roomCodeField.maxLength = 6;
            _roomCodeField.style.fontSize = Mathf.RoundToInt(13 * CommonspolyAccessibility.TextScale);
            joinPanel.Add(_roomCodeField);
            _joinButton = MakeButton(L("lobby.join", "UNIRME"), JoinByCode, false);
            joinPanel.Add(_joinButton);
            actions.Add(joinPanel);
            scroll.Add(actions);

            var rooms = MakePanel();
            rooms.Add(MakeLabel(L("lobby.rooms", "SALAS PÚBLICAS"), 15, true, new Color(0.95f, 0.72f, 0.22f)));
            _refreshButton = MakeButton(L("lobby.refresh", "ACTUALIZAR LISTA"), RefreshPublicRooms, false);
            rooms.Add(_refreshButton);
            _roomList = new VisualElement();
            rooms.Add(_roomList);
            scroll.Add(rooms);

            var current = MakePanel();
            current.style.marginTop = 12;
            current.Add(MakeLabel(L("lobby.current", "TU SALA"), 15, true, new Color(0.95f, 0.72f, 0.22f)));
            _roomCodeLabel = MakeLabel(L("lobby.not_in_room", "Todavía no estás en una sala."), 18, true, Color.white);
            current.Add(_roomCodeLabel);
            _memberList = new VisualElement();
            current.Add(_memberList);
            _readyButton = MakeButton(L("lobby.ready", "CAMBIAR DISPONIBILIDAD"), ToggleReady, false);
            _launchButton = MakeButton(L("lobby.launch", "INICIAR PARTIDA (ANFITRIÓN)"), LaunchRoom, true);
            _leaveButton = MakeButton(L("lobby.leave", "SALIR DE LA SALA"), LeaveRoom, false);
            current.Add(_readyButton);
            current.Add(_launchButton);
            current.Add(_leaveButton);
            scroll.Add(current);

            _status = MakeLabel(L("lobby.disconnected", "Desconectado · iniciá sesión para continuar."), 13, true, new Color(0.55f, 0.86f, 0.67f));
            _status.style.marginTop = 14;
            scroll.Add(_status);
            RefreshButtonStates();
        }

        private void CreateRoom()
        {
            try
            {
                if (_authenticatedTransport == null || !_authenticatedTransport.IsAuthenticated)
                {
                    SetStatus(L("lobby.status.login_required", "Primero iniciá sesión con una cuenta verificada."));
                    return;
                }

                string difficulty = DifficultyValue(_difficultyField.value);
                NetworkRoomDescriptor room = CommonspolyFirestoreRoomProvisioning.CreateWaitingRoomDescriptor(
                    _authenticatedTransport.Identity.Uid,
                    _aliasField.value,
                    _selectedCharacterId,
                    difficulty,
                    "EXPANDED",
                    4,
                    _publicToggle.value);

                if (_networkSession == null)
                {
                    SetStatus(L("lobby.status.session_missing", "La sesión de red no fue inicializada."));
                    return;
                }
                string rejection;
                if (!_networkSession.TryCreateRoom(room, out rejection))
                {
                    ReportError(rejection ?? "ROOM_CREATE_REJECTED");
                    return;
                }
                SetStatus(L("lobby.status.create_sent", "Solicitud de creación enviada. Esperando confirmación de Firestore…"));
            }
            catch (Exception ex) { ReportError(ex.Message); }
        }

        private void JoinByCode()
        {
            try
            {
                if (_transport == null) { SetStatus(L("lobby.status.configure_transport", "Configurá primero el transporte.")); return; }
                if (_networkSession == null || _authenticatedTransport == null ||
                    _authenticatedTransport.Identity == null)
                {
                    SetStatus(L("lobby.status.auth_session_missing", "La sesión autenticada no está preparada."));
                    return;
                }
                string rejection;
                if (!_networkSession.JoinRoomByCodeAuthenticated(
                    _authenticatedTransport.Identity.Uid,
                    (_roomCodeField.value ?? string.Empty).Trim().ToUpperInvariant(),
                    out rejection))
                {
                    ReportError(rejection ?? "ROOM_JOIN_REJECTED");
                    return;
                }
                SetStatus(L("lobby.status.searching", "Buscando sala y verificando tu invitación…"));
            }
            catch (Exception ex) { ReportError(ex.Message); }
        }

        private void RefreshPublicRooms()
        {
            try
            {
                if (_transport == null) { SetStatus(L("lobby.status.configure_transport", "Configurá primero el transporte.")); return; }
                if (_networkSession == null)
                {
                    SetStatus(L("lobby.status.session_missing", "La sesión de red no fue inicializada."));
                    return;
                }
                string rejection;
                if (!_networkSession.TryFetchPublicWaitingRooms(20, RenderPublicRooms, out rejection))
                {
                    ReportError(rejection ?? "PUBLIC_ROOMS_FETCH_REJECTED");
                    return;
                }
                SetStatus(L("lobby.status.refreshing", "Actualizando salas públicas…"));
            }
            catch (Exception ex) { ReportError(ex.Message); }
        }

        private void RenderPublicRooms(IList<NetworkRoomDescriptor> rooms)
        {
            _roomList.Clear();
            if (rooms == null || rooms.Count == 0)
            {
                _roomList.Add(MakeLabel(L("lobby.rooms.empty", "No hay salas públicas disponibles en este momento."), 12, false, Color.white));
                return;
            }

            foreach (NetworkRoomDescriptor room in rooms)
            {
                if (room == null) continue;
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.paddingTop = 8;
                row.style.paddingBottom = 8;
                row.Add(MakeLabel(room.RoomCode + " · " + room.Members.Count + "/" + room.MaxPlayers +
                    " · " + room.Difficulty, 12, true, Color.white));
                var join = MakeButton(L("lobby.room.join", "ENTRAR"), () =>
                {
                    try
                    {
                        string rejection = null;
                        if (_networkSession == null || _authenticatedTransport == null ||
                            _authenticatedTransport.Identity == null ||
                            !_networkSession.JoinRoomAuthenticated(
                                _authenticatedTransport.Identity.Uid, room.RoomId, out rejection))
                        {
                            ReportError(rejection ?? "PUBLIC_ROOM_JOIN_REJECTED");
                            return;
                        }
                        SetStatus(CommonspolyLocalization.Format("lobby.status.joining_room", "Ingresando a {0}…", room.RoomCode));
                    }
                    catch (Exception ex) { ReportError(ex.Message); }
                }, false);
                row.Add(join);
                _roomList.Add(row);
            }
        }

        private void ToggleReady()
        {
            try
            {
                if (_transport == null || _currentRoom == null) return;
                _ready = !_ready;
                string rejection = null;
                if (_networkSession == null ||
                    !_networkSession.TryUpdateMemberSelection(_selectedCharacterId, _ready, out rejection))
                {
                    _ready = !_ready;
                    ReportError(rejection ?? "MEMBER_SELECTION_REJECTED");
                    return;
                }
                SetStatus(_ready ? L("lobby.status.ready", "Disponibilidad enviada.") : L("lobby.status.not_ready", "Disponibilidad retirada."));
            }
            catch (Exception ex) { ReportError(ex.Message); }
        }

        private void LaunchRoom()
        {
            if (networkGameBridge == null)
            {
                SetStatus(L("lobby.status.bridge_missing", "Falta asignar CommonspolyNetworkGameBridge en la escena."));
                return;
            }
            string rejection;
            uint seed = unchecked((uint)DateTime.UtcNow.Ticks);
            if (!networkGameBridge.TryLaunchOnlineRoom(seed, out rejection))
            {
                ReportError(rejection ?? "ROOM_LAUNCH_REJECTED");
                return;
            }
            SetStatus(L("lobby.status.launch_sent", "Solicitud de inicio enviada. Esperando confirmación autoritativa…"));
        }

        private void LeaveRoom()
        {
            try
            {
                if (_networkSession != null) _networkSession.LeaveRoom();
                else _transport?.LeaveRoom();
                _currentRoom = null;
                _memberList.Clear();
                _roomCodeLabel.text = L("lobby.not_in_room", "Todavía no estás en una sala.");
                SetStatus(L("lobby.status.left", "Saliste de la sala."));
                RefreshButtonStates();
            }
            catch (Exception ex) { ReportError(ex.Message); }
        }

        private void OnRoomDescriptorReceived(NetworkRoomDescriptor room)
        {
            _currentRoom = room;
            if (room.Status == NetworkRoomStatus.Playing)
            {
                SetStatus(L("lobby.status.started", "Partida iniciada · presioná Escape para volver al vestíbulo."));
                if (_document != null) _document.enabled = false;
            }
            else
            {
                if (_document != null && !_document.enabled)
                {
                    _document.enabled = true;
                    BuildInterface();
                }
                RenderRoom(room);
                SetStatus(room.Status == NetworkRoomStatus.Waiting
                    ? L("lobby.status.waiting_players", "Sala conectada · esperando participantes.")
                    : L("lobby.status.match_finished", "Partida finalizada."));
            }
            RoomDescriptorChanged?.Invoke(room);
            RefreshButtonStates();
        }

        private void Update()
        {
            if (_currentRoom == null || _currentRoom.Status != NetworkRoomStatus.Playing ||
                _document == null || (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame))
                return;

            _document.enabled = !_document.enabled;
            if (_document.enabled)
            {
                BuildInterface();
                SetStatus(L("lobby.status.in_game", "Partida en curso · Escape oculta este panel."));
            }
        }

        private void RenderRoom(NetworkRoomDescriptor room)
        {
            if (room == null) return;
            _roomCodeLabel.text = CommonspolyLocalization.Format("lobby.room_code", "CÓDIGO: {0}", room.RoomCode);
            _memberList.Clear();
            if (room.Members != null)
            {
                string localUid = _authenticatedTransport == null ||
                    _authenticatedTransport.Identity == null
                    ? string.Empty : _authenticatedTransport.Identity.Uid;
                NetworkMemberInfo localMember = room.Members.Find(member =>
                    member != null && member.Uid == localUid);
                if (localMember != null)
                {
                    _ready = localMember.Ready;
                    _selectedCharacterId = localMember.CharacterId;
                    int selectedIndex = Array.IndexOf(CharacterIds, _selectedCharacterId);
                    if (selectedIndex >= 0 && _characterField != null)
                        _characterField.index = selectedIndex;
                }

                foreach (NetworkMemberInfo member in room.Members)
                {
                    if (member == null) continue;
                    string flags = member.IsHost ? " · ANFITRIÓN" : string.Empty;
                    flags += member.Ready ? " · LISTO" : " · ELIGIENDO";
                    flags += member.Connected ? string.Empty : " · DESCONECTADO";
                    _memberList.Add(MakeLabel(member.DisplayAlias + " · " + member.CharacterId + flags,
                        13, member.IsHost, Color.white));
                }
            }
            RefreshButtonStates();
        }

        private void OnConnectionStateChanged(NetworkConnectionState state)
        {
            if (state == NetworkConnectionState.Connected &&
                _networkSession != null && _authenticatedTransport != null &&
                _authenticatedTransport.Identity != null &&
                _networkSession.LocalUid != _authenticatedTransport.Identity.Uid)
            {
                string adoptionError;
                if (!_networkSession.AdoptAuthenticatedConnection(
                    _authenticatedTransport.Identity.Uid, out adoptionError))
                {
                    ReportError(adoptionError ?? "NETWORK_SESSION_ADOPTION_FAILED");
                    return;
                }
            }

            switch (state)
            {
                case NetworkConnectionState.Connecting: SetStatus(L("lobby.status.connecting", "Conectando…")); break;
                case NetworkConnectionState.Connected: SetStatus(L("lobby.status.connected", "Conectado · cuenta autenticada.")); break;
                case NetworkConnectionState.Reconnecting: SetStatus(L("lobby.status.reconnecting", "Reconectando…")); break;
                case NetworkConnectionState.Failed: SetStatus(L("lobby.status.failed", "Falló la conexión o autenticación.")); break;
                default: SetStatus(L("lobby.status.disconnected", "Desconectado.")); break;
            }
            RefreshButtonStates();
        }

        private void RefreshButtonStates()
        {
            bool authenticated = _authenticatedTransport != null && _authenticatedTransport.IsAuthenticated;
            if (_createButton != null) _createButton.SetEnabled(authenticated && _currentRoom == null);
            if (_joinButton != null) _joinButton.SetEnabled(authenticated && _currentRoom == null);
            if (_refreshButton != null) _refreshButton.SetEnabled(authenticated);
            if (_readyButton != null) _readyButton.SetEnabled(authenticated && _currentRoom != null &&
                _currentRoom.Status == NetworkRoomStatus.Waiting);
            if (_leaveButton != null) _leaveButton.SetEnabled(_currentRoom != null);
            if (_launchButton != null) _launchButton.SetEnabled(authenticated &&
                _currentRoom != null && _currentRoom.Status == NetworkRoomStatus.Waiting &&
                _currentRoom.HostUid == (_authenticatedTransport == null ||
                    _authenticatedTransport.Identity == null ? string.Empty : _authenticatedTransport.Identity.Uid) &&
                networkGameBridge != null);
        }

        private void OnBridgeActionRejected(string actionId, string reason)
        {
            // Keep technical details for diagnostics, never expose codes or IDs in player copy.
            LobbyError?.Invoke((actionId ?? string.Empty) + ": " + (reason ?? "UNKNOWN"));
            SetStatus(CommonspolyLocalization.Get("lobby.error.action_rejected",
                "La acción no pudo completarse. Revisá el estado de la sala e intentá nuevamente."));
        }

        private void ReportError(string message)
        {
            SetStatus(CommonspolyNetworkErrorText.ToPlayerMessage(message));
            LobbyError?.Invoke(message);
        }

        private void SetStatus(string message)
        {
            if (_status != null) _status.text = message ?? string.Empty;
        }

        private static string DifficultyValue(string label)
        {
            if (label == "Comúnlandia" || label == "Commonland") return "COMUNLANDIA";
            if (label == "Mad Max") return "MAD_MAX";
            return "EN_TRANSICION";
        }

        private static VisualElement MakePanel()
        {
            var panel = new VisualElement();
            panel.style.paddingLeft = 14;
            panel.style.paddingRight = 14;
            panel.style.paddingTop = 12;
            panel.style.paddingBottom = 12;
            panel.style.marginBottom = 10;
            panel.style.backgroundColor = CommonspolyAccessibility.HighContrast ? Color.black : new Color(0.12f, 0.16f, 0.18f);
            panel.style.borderTopLeftRadius = 8;
            panel.style.borderTopRightRadius = 8;
            panel.style.borderBottomLeftRadius = 8;
            panel.style.borderBottomRightRadius = 8;
            return panel;
        }

        private static Label MakeLabel(string value, int size, bool bold, Color color)
        {
            var label = new Label(value);
            label.style.fontSize = Mathf.RoundToInt(size * CommonspolyAccessibility.TextScale);
            label.style.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal;
            label.style.color = CommonspolyAccessibility.HighContrast ? Color.white : color;
            label.style.marginBottom = 5;
            return label;
        }

        private static Button MakeButton(string title, Action callback, bool primary)
        {
            var button = new Button(callback) { text = title };
            button.style.minHeight = 38;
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
            button.style.marginTop = 6;
            button.style.marginRight = 8;
            button.style.paddingLeft = 14;
            button.style.paddingRight = 14;
            button.style.backgroundColor = CommonspolyAccessibility.HighContrast
                ? (primary ? new Color(1f, 0.88f, 0.20f, 1f) : Color.black)
                : (primary ? new Color(0.72f, 0.48f, 0.12f) : new Color(0.2f, 0.29f, 0.31f));
            button.style.color = CommonspolyAccessibility.HighContrast && primary ? Color.black : Color.white;
            button.style.fontSize = Mathf.RoundToInt(13 * CommonspolyAccessibility.TextScale);
            return button;
        }
    }
}
