using System;
using System.Collections.Generic;
using UnityEngine.EventSystems;
using Commonspoly.Core.Data;
using Commonspoly.Core.Domain;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Commonspoly.Presentation.Board
{
    /// <summary>
    /// Lightweight, procedural URP-compatible board view. The domain remains the source
    /// of truth; this component only renders the board and player markers.
    /// </summary>
    public sealed class CommonspolyBoardView3D : MonoBehaviour
    {
        [SerializeField] private float boardHeight = 0.15f;
        [SerializeField] private float tokenHeight = 0.55f;
        [SerializeField] private float tokenRadius = 0.28f;
        [SerializeField, Min(0.05f)] private float tokenMoveDuration = 0.42f;
        [SerializeField, Min(0f)] private float tokenMoveArcHeight = 0.85f;
        [SerializeField] private bool showTileLabels = true;
        [SerializeField] private bool generateColliders;
        [SerializeField] private bool castTileShadows;

        private readonly Dictionary<string, Material> _materials = new Dictionary<string, Material>();
        private readonly Dictionary<Collider, BoardTile> _tileByCollider = new Dictionary<Collider, BoardTile>();
        private BoardTile _selectedTile;
        private readonly List<BoardTile> _navigableTiles = new List<BoardTile>();
        private int _selectedTileIndex = -1;
        private string _lastCameraFollowPlayerId;
        private int _lastCameraFollowPosition = int.MinValue;
        private const float TapMovementThreshold = 18f;

        public event Action<BoardTile> TileSelected;
        public BoardTile SelectedTile => _selectedTile;
        private Transform _tileRoot;
        private Transform _tokenRoot;
        private Transform _speculatorRoot;
        private Transform _effectRoot;
        private GameState _lastState;

        private void Update()
        {
            HandlePointerSelection();
            HandleKeyboardAndGamepadNavigation();
        }

        private void HandlePointerSelection()
        {
            if (Input.GetMouseButtonDown(0) &&
                (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
                TrySelectAtScreenPosition(Input.mousePosition);

            if (Input.touchCount <= 0) return;
            for (var i = 0; i < Input.touchCount; i++)
            {
                var touch = Input.GetTouch(i);
                if (touch.phase != TouchPhase.Ended ||
                    touch.deltaPosition.sqrMagnitude > TapMovementThreshold * TapMovementThreshold)
                    continue;
                if (EventSystem.current != null &&
                    EventSystem.current.IsPointerOverGameObject(touch.fingerId))
                    continue;
                TrySelectAtScreenPosition(touch.position);
                break;
            }
        }

        private void TrySelectAtScreenPosition(Vector2 screenPosition)
        {
            var camera = Camera.main;
            if (camera == null) return;
            var ray = camera.ScreenPointToRay(screenPosition);
            if (!Physics.Raycast(ray, out var hit, 500f)) return;
            if (_tileByCollider.TryGetValue(hit.collider, out var tile))
                SelectTile(tile);
        }

        private void HandleKeyboardAndGamepadNavigation()
        {
            var direction = 0;
            if (Keyboard.current != null)
            {
                if (Keyboard.current.rightArrowKey.wasPressedThisFrame ||
                    Keyboard.current.downArrowKey.wasPressedThisFrame ||
                    Keyboard.current.pageDownKey.wasPressedThisFrame)
                    direction = 1;
                else if (Keyboard.current.leftArrowKey.wasPressedThisFrame ||
                         Keyboard.current.upArrowKey.wasPressedThisFrame ||
                         Keyboard.current.pageUpKey.wasPressedThisFrame)
                    direction = -1;
                else if (Keyboard.current.enterKey.wasPressedThisFrame ||
                         Keyboard.current.numpadEnterKey.wasPressedThisFrame)
                {
                    if (_selectedTile != null) TileSelected?.Invoke(_selectedTile);
                }
            }

            var gamepad = Gamepad.current;
            if (gamepad != null)
            {
                if (gamepad.dpad.right.wasPressedThisFrame ||
                    gamepad.dpad.down.wasPressedThisFrame)
                    direction = 1;
                else if (gamepad.dpad.left.wasPressedThisFrame ||
                         gamepad.dpad.up.wasPressedThisFrame)
                    direction = -1;
                if (gamepad.buttonSouth.wasPressedThisFrame && _selectedTile != null)
                    TileSelected?.Invoke(_selectedTile);
            }

            if (direction == 0 || _navigableTiles.Count == 0) return;
            var next = _selectedTileIndex < 0
                ? (direction > 0 ? 0 : _navigableTiles.Count - 1)
                : (_selectedTileIndex + direction + _navigableTiles.Count) % _navigableTiles.Count;
            SelectTile(_navigableTiles[next]);
        }

        public void SelectTile(BoardTile tile)
        {
            if (tile == null) return;
            _selectedTile = tile;
            _selectedTileIndex = _navigableTiles.FindIndex(candidate => candidate.Id == tile.Id);
            RefreshSelectionHighlight();
            TileSelected?.Invoke(tile);
        }

        public void ClearTileSelection()
        {
            _selectedTile = null;
            _selectedTileIndex = -1;
            RefreshSelectionHighlight();
        }

        public void Render(GameState state)
        {
            if (state == null || state.Tiles == null) return;
            var previousState = _lastState;
            EnsureRoots();
            ClearChildren(_tileRoot);
            ClearChildren(_tokenRoot);
            ClearChildren(_speculatorRoot);
            _tileByCollider.Clear();
            _navigableTiles.Clear();
            _navigableTiles.AddRange(state.Tiles);

            foreach (var tile in state.Tiles)
                CreateTile(tile);

            RenderGoodStateChanges(state, previousState);
            RenderEnvironmentalEventChanges(state, previousState);
            UpdateCameraBoardBounds(state.Tiles);
            UpdateCameraPlayerFollow(state);

            if (_selectedTile != null)
            {
                var selectedId = _selectedTile.Id;
                _selectedTile = state.Tiles.Find(t => t.Id == selectedId);
                _selectedTileIndex = _selectedTile == null
                    ? -1
                    : _navigableTiles.FindIndex(t => t.Id == selectedId);
            }
            else
            {
                _selectedTileIndex = -1;
            }
            CreateActiveTileHighlight(state);
            RefreshSelectionHighlight();

            if (state.Players != null)
                for (var i = 0; i < state.Players.Count; i++)
                    CreatePlayerToken(state, state.Players[i], i, previousState);

            RenderPlayerStatChanges(state, previousState);

            if (state.Speculators != null)
                for (var i = 0; i < state.Speculators.Count; i++)
                    CreateSpeculatorToken(state, state.Speculators[i], i, previousState);

            CreateCenterDecoration(state.Tiles);
            CreateEnvironmentalStatusPlaque(state);
            _lastState = state;
        }

        private void UpdateCameraBoardBounds(List<BoardTile> tiles)
        {
            if (tiles == null || tiles.Count == 0) return;

            var minX = float.PositiveInfinity;
            var maxX = float.NegativeInfinity;
            var minY = float.PositiveInfinity;
            var maxY = float.NegativeInfinity;
            var minZ = float.PositiveInfinity;
            var maxZ = float.NegativeInfinity;

            foreach (var tile in tiles)
            {
                var halfWidth = Mathf.Max(0.1f, tile.Width) * 0.5f;
                var halfDepth = Mathf.Max(0.1f, tile.Depth) * 0.5f;
                var rotation = Quaternion.Euler(0f, tile.Rotation, 0f);
                var tileCenter = new Vector3(tile.X, 0f, tile.Z);
                IncludeCameraBoundsPoint(tileCenter + rotation * new Vector3(-halfWidth, 0f, -halfDepth),
                    ref minX, ref maxX, ref minY, ref maxY, ref minZ, ref maxZ);
                IncludeCameraBoundsPoint(tileCenter + rotation * new Vector3(-halfWidth, 0f, halfDepth),
                    ref minX, ref maxX, ref minY, ref maxY, ref minZ, ref maxZ);
                IncludeCameraBoundsPoint(tileCenter + rotation * new Vector3(halfWidth, 0f, -halfDepth),
                    ref minX, ref maxX, ref minY, ref maxY, ref minZ, ref maxZ);
                IncludeCameraBoundsPoint(tileCenter + rotation * new Vector3(halfWidth, 0f, halfDepth),
                    ref minX, ref maxX, ref minY, ref maxY, ref minZ, ref maxZ);
            }

            var bounds = new Bounds(
                new Vector3((minX + maxX) * 0.5f, (minY + maxY) * 0.5f,
                    (minZ + maxZ) * 0.5f),
                new Vector3(Mathf.Max(1f, maxX - minX),
                    Mathf.Max(boardHeight, maxY - minY), Mathf.Max(1f, maxZ - minZ)));
            var mainCamera = Camera.main;
            if (mainCamera == null) return;
            var controller = mainCamera.GetComponent<CommonspolyCameraController>();
            if (controller != null) controller.SetBoardBounds(bounds);
        }

        private void IncludeCameraBoundsPoint(
            Vector3 localPoint,
            ref float minX, ref float maxX,
            ref float minY, ref float maxY,
            ref float minZ, ref float maxZ)
        {
            var world = transform.TransformPoint(localPoint);
            minX = Mathf.Min(minX, world.x);
            maxX = Mathf.Max(maxX, world.x);
            minY = Mathf.Min(minY, world.y);
            maxY = Mathf.Max(maxY, world.y);
            minZ = Mathf.Min(minZ, world.z);
            maxZ = Mathf.Max(maxZ, world.z);
        }

        private void UpdateCameraPlayerFollow(GameState state)
        {
            var activePlayer = state != null ? state.ActivePlayer : null;
            if (activePlayer == null) return;
            if (activePlayer.Id == _lastCameraFollowPlayerId &&
                activePlayer.Position == _lastCameraFollowPosition)
                return;

            var tile = state.Tiles.Find(candidate => candidate.Id == activePlayer.Position);
            if (tile == null) return;

            var mainCamera = Camera.main;
            if (mainCamera == null) return;
            var controller = mainCamera.GetComponent<CommonspolyCameraController>();
            if (controller == null) return;

            var localPosition = new Vector3(tile.X, boardHeight * 0.5f, tile.Z);
            controller.FocusOn(transform.TransformPoint(localPosition));
            _lastCameraFollowPlayerId = activePlayer.Id;
            _lastCameraFollowPosition = activePlayer.Position;
        }

        private void EnsureRoots()
        {
            if (_tileRoot == null)
            {
                var root = new GameObject("Board Tiles");
                root.transform.SetParent(transform, false);
                _tileRoot = root.transform;
            }
            if (_tokenRoot == null)
            {
                var root = new GameObject("Player Tokens");
                root.transform.SetParent(transform, false);
                _tokenRoot = root.transform;
            }
            if (_speculatorRoot == null)
            {
                var root = new GameObject("Speculator Tokens");
                root.transform.SetParent(transform, false);
                _speculatorRoot = root.transform;
            }
            if (_effectRoot == null)
            {
                var root = new GameObject("Board Effects");
                root.transform.SetParent(transform, false);
                _effectRoot = root.transform;
            }
        }

        private void CreateTile(BoardTile tile)
        {
            var tileWidth = Mathf.Max(0.2f, tile.Width);
            var tileDepth = Mathf.Max(0.2f, tile.Depth);
            var tileRoot = new GameObject(tile.Id.ToString("00") + "_" + tile.Code);
            tileRoot.transform.SetParent(_tileRoot, false);
            tileRoot.transform.localPosition = new Vector3(tile.X, 0f, tile.Z);
            tileRoot.transform.localRotation = Quaternion.Euler(0f, tile.Rotation, 0f);
            var tileCollider = tileRoot.AddComponent<BoxCollider>();
            tileCollider.center = new Vector3(0f, boardHeight * 0.035f, 0f);
            tileCollider.size = new Vector3(tileWidth, Mathf.Max(0.12f, boardHeight), tileDepth);
            _tileByCollider[tileCollider] = tile;

            // A dark, slightly oversized lower slab creates a visible edge around each tile.
            CreateTokenPart(tileRoot.transform, PrimitiveType.Cube, "Tile_Edge",
                new Vector3(0f, -boardHeight * 0.20f, 0f),
                new Vector3(tileWidth + 0.10f, boardHeight * 0.56f, tileDepth + 0.10f),
                GetMaterial("tile_edge", new Color(0.045f, 0.075f, 0.08f)), false);

            var surface = GameObject.CreatePrimitive(PrimitiveType.Cube);
            surface.name = "Tile_Surface";
            surface.transform.SetParent(tileRoot.transform, false);
            surface.transform.localPosition = new Vector3(0f, boardHeight * 0.035f, 0f);
            surface.transform.localScale = new Vector3(
                tileWidth, boardHeight * 0.90f, tileDepth);

            var surfaceCollider = surface.GetComponent<Collider>();
            if (surfaceCollider != null)
            {
                if (generateColliders)
                    _tileByCollider[surfaceCollider] = tile;
                else if (Application.isPlaying)
                    Destroy(surfaceCollider);
                else
                    DestroyImmediate(surfaceCollider);
            }

            var renderer = surface.GetComponent<Renderer>();
            renderer.sharedMaterial = GetTileMaterial(tile);
            renderer.shadowCastingMode = castTileShadows
                ? UnityEngine.Rendering.ShadowCastingMode.On
                : UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = true;

            if (showTileLabels && tile.Category != TileCategory.Resource)
                CreateLabel(tile);
        }

        private void CreateLabel(BoardTile tile)
        {
            var labelObject = new GameObject("Label_" + tile.Id);
            labelObject.transform.SetParent(_tileRoot, false);
            labelObject.transform.localPosition = new Vector3(tile.X, boardHeight + 0.10f, tile.Z);
            labelObject.transform.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.back);
            labelObject.transform.localScale = Vector3.one * 0.14f;
            var text = labelObject.AddComponent<TextMesh>();
            text.text = CommonspolyBoardText.Name(tile);
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.fontSize = 48;
            text.characterSize = 0.12f;
            text.color = new Color(0.08f, 0.1f, 0.13f);
        }

        private void RefreshSelectionHighlight()
        {
            if (_tileRoot == null) return;
            var existing = _tileRoot.Find("Selected Tile Highlight");
            if (existing != null)
            {
                if (Application.isPlaying) Destroy(existing.gameObject);
                else DestroyImmediate(existing.gameObject);
            }
            if (_selectedTile == null) return;

            var tile = _selectedTile;
            var highlight = new GameObject("Selected Tile Highlight");
            highlight.transform.SetParent(_tileRoot, false);
            highlight.transform.localPosition = new Vector3(tile.X, boardHeight * 0.5f + 0.075f, tile.Z);
            highlight.transform.localRotation = Quaternion.Euler(0f, tile.Rotation, 0f);
            var width = Mathf.Max(0.2f, tile.Width);
            var depth = Mathf.Max(0.2f, tile.Depth);
            const float border = 0.045f;
            var material = GetMaterial("selected_tile_highlight", new Color(1f, 0.82f, 0.20f));
            CreateHighlightSegment(highlight.transform, "Selected_Front", new Vector3(0f, 0f, depth * 0.5f), new Vector3(width + border, border, border), material);
            CreateHighlightSegment(highlight.transform, "Selected_Back", new Vector3(0f, 0f, -depth * 0.5f), new Vector3(width + border, border, border), material);
            CreateHighlightSegment(highlight.transform, "Selected_Left", new Vector3(-width * 0.5f, 0f, 0f), new Vector3(border, border, depth + border), material);
            CreateHighlightSegment(highlight.transform, "Selected_Right", new Vector3(width * 0.5f, 0f, 0f), new Vector3(border, border, depth + border), material);
        }

        private void CreateActiveTileHighlight(GameState state)
        {
            var activePlayer = state.ActivePlayer;
            if (activePlayer == null) return;

            var tile = state.Tiles.Find(t => t.Id == activePlayer.Position);
            if (tile == null) return;

            var highlight = new GameObject("Active Player Tile Highlight");
            highlight.transform.SetParent(_tileRoot, false);
            highlight.transform.localPosition = new Vector3(
                tile.X, boardHeight * 0.5f + 0.035f, tile.Z);
            highlight.transform.localRotation = Quaternion.Euler(0f, tile.Rotation, 0f);

            var width = Mathf.Max(0.2f, tile.Width);
            var depth = Mathf.Max(0.2f, tile.Depth);
            var border = 0.075f;
            var material = GetMaterial("active_tile_highlight", new Color(0.18f, 0.94f, 0.72f));

            CreateHighlightSegment(highlight.transform, "Highlight_Front",
                new Vector3(0f, 0f, depth * 0.5f),
                new Vector3(width + border, border, border), material);
            CreateHighlightSegment(highlight.transform, "Highlight_Back",
                new Vector3(0f, 0f, -depth * 0.5f),
                new Vector3(width + border, border, border), material);
            CreateHighlightSegment(highlight.transform, "Highlight_Left",
                new Vector3(-width * 0.5f, 0f, 0f),
                new Vector3(border, border, depth + border), material);
            CreateHighlightSegment(highlight.transform, "Highlight_Right",
                new Vector3(width * 0.5f, 0f, 0f),
                new Vector3(border, border, depth + border), material);
        }

        private static void CreateHighlightSegment(
            Transform parent, string objectName, Vector3 localPosition,
            Vector3 localScale, Material material)
        {
            var segment = GameObject.CreatePrimitive(PrimitiveType.Cube);
            segment.name = objectName;
            segment.transform.SetParent(parent, false);
            segment.transform.localPosition = localPosition;
            segment.transform.localScale = localScale;

            var collider = segment.GetComponent<Collider>();
            if (collider != null) Destroy(collider);

            var renderer = segment.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private void CreatePlayerToken(
            GameState state, PlayerState player, int playerIndex, GameState previousState)
        {
            var tile = state.Tiles.Find(t => t.Id == player.Position);
            if (tile == null) return;

            var sameTileIndex = 0;
            for (var i = 0; i < playerIndex; i++)
                if (state.Players[i].Position == player.Position) sameTileIndex++;

            var angle = sameTileIndex * Mathf.PI * 2f / Mathf.Max(1, state.Players.Count);
            var offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * tokenRadius * 0.72f;
            var targetPosition = new Vector3(
                tile.X, boardHeight * 0.485f + 0.002f, tile.Z) + offset;
            var startPosition = targetPosition;
            var shouldAnimate = false;

            if (previousState != null && previousState.Players != null && previousState.Tiles != null)
            {
                var previousPlayer = previousState.Players.Find(p => p.Id == player.Id);
                if (previousPlayer != null && previousPlayer.Position != player.Position)
                {
                    var previousTile = previousState.Tiles.Find(t => t.Id == previousPlayer.Position);
                    if (previousTile != null)
                    {
                        startPosition = new Vector3(
                            previousTile.X, boardHeight * 0.5f + 0.015f, previousTile.Z) + offset;
                        shouldAnimate = true;
                        SpawnBoardPulse(targetPosition, ParseColor(player.Color, Color.cyan),
                            tokenRadius * 0.82f);
                    }
                }
            }

            var token = new GameObject("Token_" + player.Id);
            token.transform.SetParent(_tokenRoot, false);
            token.transform.localPosition = startPosition;

            var visualRoot = new GameObject("Token_Visual").transform;
            visualRoot.SetParent(token.transform, false);
            var idle = visualRoot.gameObject.AddComponent<CommonspolyTokenIdle>();
            idle.Configure(0.018f, 1.7f, 9f, playerIndex * 0.83f);

            var playerColor = ParseColor(player.Color, Color.cyan);
            var baseMaterial = GetMaterial("token_base", new Color(0.055f, 0.075f, 0.08f));
            var bodyMaterial = GetMaterial("player_" + player.Id, playerColor);
            var trimMaterial = GetMaterial(
                "player_trim_" + player.Id, Color.Lerp(playerColor, Color.white, 0.38f));
            var headMaterial = GetMaterial(
                "player_head_" + player.Id, Color.Lerp(playerColor, Color.white, 0.62f));

            CreateTokenPart(visualRoot, PrimitiveType.Cylinder, "Pawn_Base",
                new Vector3(0f, 0.055f, 0f),
                new Vector3(tokenRadius * 1.30f, 0.055f, tokenRadius * 1.30f), baseMaterial, true);
            CreateTokenPart(visualRoot, PrimitiveType.Cylinder, "Pawn_Base_Rim",
                new Vector3(0f, 0.112f, 0f),
                new Vector3(tokenRadius * 1.12f, 0.020f, tokenRadius * 1.12f), trimMaterial, true);
            CreateTokenPart(visualRoot, PrimitiveType.Capsule, "Pawn_Body",
                new Vector3(0f, tokenHeight * 0.43f, 0f),
                new Vector3(tokenRadius * 0.78f, tokenHeight * 0.30f, tokenRadius * 0.78f),
                bodyMaterial, true);
            CreateTokenPart(visualRoot, PrimitiveType.Cylinder, "Pawn_Collar",
                new Vector3(0f, tokenHeight * 0.69f, 0f),
                new Vector3(tokenRadius * 0.42f, 0.035f, tokenRadius * 0.42f),
                trimMaterial, true);
            CreateTokenPart(visualRoot, PrimitiveType.Sphere, "Pawn_Head",
                new Vector3(0f, tokenHeight * 0.88f, 0f),
                Vector3.one * (tokenRadius * 0.72f), headMaterial, true);
            CreateTokenPart(visualRoot, PrimitiveType.Sphere, "Pawn_Front_Emblem",
                new Vector3(0f, tokenHeight * 0.44f, tokenRadius * 0.305f),
                Vector3.one * (tokenRadius * 0.20f), trimMaterial, true);

            if (shouldAnimate)
            {
                var motion = token.AddComponent<CommonspolyTokenMotion>();
                motion.Play(targetPosition, tokenMoveDuration, tokenMoveArcHeight);
            }
        }

        private void CreateSpeculatorToken(
            GameState state, SpeculatorState speculator, int speculatorIndex, GameState previousState)
        {
            var tile = state.Tiles.Find(t => t.Id == speculator.Position);
            if (tile == null) return;

            var angle = (speculatorIndex + 0.5f) * Mathf.PI * 2f /
                        Mathf.Max(1, state.Speculators.Count);
            var offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 0.78f;
            var targetPosition = new Vector3(
                tile.X, boardHeight * 0.485f + 0.002f, tile.Z) + offset;
            var startPosition = targetPosition;
            var shouldAnimate = false;
            if (previousState != null && previousState.Speculators != null &&
                previousState.Tiles != null)
            {
                var previousSpeculator = previousState.Speculators.Find(item => item.Id == speculator.Id);
                if (previousSpeculator != null && previousSpeculator.Position != speculator.Position)
                {
                    var previousTile = previousState.Tiles.Find(item => item.Id == previousSpeculator.Position);
                    if (previousTile != null)
                    {
                        startPosition = new Vector3(
                            previousTile.X, boardHeight * 0.5f + 0.015f, previousTile.Z) + offset;
                        shouldAnimate = true;
                    }
                }
            }

            var fallback = speculatorIndex % 2 == 0
                ? new Color(0.88f, 0.20f, 0.12f)
                : new Color(0.36f, 0.12f, 0.48f);
            var visualColor = ParseColor(speculator.Color, fallback);
            // The source catalog uses neutral white placeholder colors for speculators.
            if (visualColor.grayscale > 0.82f)
                visualColor = fallback;

            var token = new GameObject("Speculator_" + speculator.Id);
            token.transform.SetParent(_speculatorRoot, false);
            token.transform.localPosition = startPosition;

            var visualRoot = new GameObject("Speculator_Visual").transform;
            visualRoot.SetParent(token.transform, false);
            var idle = visualRoot.gameObject.AddComponent<CommonspolyTokenIdle>();
            idle.Configure(0.012f, 1.15f, 5f, speculatorIndex * 1.31f);

            var darkMaterial = GetMaterial("speculator_base", new Color(0.035f, 0.025f, 0.04f));
            var bodyMaterial = GetMaterial("speculator_" + speculator.Id, visualColor);
            var accentMaterial = GetMaterial(
                "speculator_accent_" + speculator.Id,
                Color.Lerp(visualColor, new Color(1f, 0.22f, 0.12f), 0.45f));

            CreateTokenPart(visualRoot, PrimitiveType.Cylinder, "Speculator_Base",
                new Vector3(0f, 0.055f, 0f),
                new Vector3(0.34f, 0.055f, 0.34f), darkMaterial, true);
            CreateTokenPart(visualRoot, PrimitiveType.Cylinder, "Speculator_Red_Ring",
                new Vector3(0f, 0.115f, 0f),
                new Vector3(0.29f, 0.025f, 0.29f), accentMaterial, true);
            CreateTokenPart(visualRoot, PrimitiveType.Capsule, "Speculator_Body",
                new Vector3(0f, 0.34f, 0f),
                new Vector3(0.20f, 0.25f, 0.20f), bodyMaterial, true);
            CreateTokenPart(visualRoot, PrimitiveType.Sphere, "Speculator_Head",
                new Vector3(0f, 0.62f, 0f),
                Vector3.one * 0.26f, darkMaterial, true);
            CreateTokenPart(visualRoot, PrimitiveType.Cube, "Speculator_Visor",
                new Vector3(0f, 0.64f, 0.115f),
                new Vector3(0.19f, 0.045f, 0.035f), accentMaterial, false);
            CreateTokenPart(visualRoot, PrimitiveType.Cube, "Speculator_Shoulder_Left",
                new Vector3(-0.19f, 0.43f, 0f),
                new Vector3(0.10f, 0.11f, 0.12f), accentMaterial, true);
            CreateTokenPart(visualRoot, PrimitiveType.Cube, "Speculator_Shoulder_Right",
                new Vector3(0.19f, 0.43f, 0f),
                new Vector3(0.10f, 0.11f, 0.12f), accentMaterial, true);

            if (shouldAnimate)
            {
                var motion = token.AddComponent<CommonspolyTokenMotion>();
                motion.Play(targetPosition, tokenMoveDuration * 1.12f, tokenMoveArcHeight * 0.72f);
                SpawnBoardPulse(targetPosition, visualColor, 0.48f);
            }
        }

        private void RenderPlayerStatChanges(GameState state, GameState previousState)
        {
            if (previousState == null || previousState.Players == null ||
                state.Players == null || state.Tiles == null) return;

            foreach (var player in state.Players)
            {
                var previousPlayer = previousState.Players.Find(candidate => candidate.Id == player.Id);
                if (previousPlayer == null) continue;

                var wellnessDelta = player.Wellness - previousPlayer.Wellness;
                var legitimacyDelta = player.Legitimacy - previousPlayer.Legitimacy;
                var reputationDelta = player.NeighborhoodReputation - previousPlayer.NeighborhoodReputation;
                if (wellnessDelta == 0 && legitimacyDelta == 0 && reputationDelta == 0) continue;

                var tile = state.Tiles.Find(candidate => candidate.Id == player.Position);
                if (tile == null) continue;

                var basePosition = new Vector3(
                    tile.X, boardHeight + tokenHeight + 0.24f, tile.Z);
                var line = 0;
                if (wellnessDelta != 0)
                {
                    PlayPlayerStatCallout(basePosition + Vector3.up * (line++ * 0.24f),
                        wellnessDelta, "BIENESTAR", new Color(0.28f, 0.92f, 0.62f));
                }
                if (legitimacyDelta != 0)
                {
                    PlayPlayerStatCallout(basePosition + Vector3.up * (line++ * 0.24f),
                        legitimacyDelta, "LEGITIMIDAD", new Color(0.36f, 0.78f, 1f));
                }
                if (reputationDelta != 0)
                {
                    PlayPlayerStatCallout(basePosition + Vector3.up * (line++ * 0.24f),
                        reputationDelta, "REPUTACIÓN", new Color(0.88f, 0.62f, 1f));
                }

                SpawnBoardPulse(
                    new Vector3(tile.X, boardHeight * 0.5f + 0.035f, tile.Z),
                    wellnessDelta < 0 || legitimacyDelta < 0 || reputationDelta < 0
                        ? new Color(1f, 0.34f, 0.28f)
                        : new Color(0.28f, 0.92f, 0.62f),
                    tokenRadius * 1.55f);
            }
        }

        private void PlayPlayerStatCallout(
            Vector3 localPosition, int delta, string label, Color color)
        {
            if (!Application.isPlaying || _effectRoot == null) return;

            var callout = new GameObject("Player Stat Change · " + label);
            callout.transform.SetParent(_effectRoot, false);
            callout.transform.localPosition = localPosition;
            var camera = Camera.main;
            if (camera != null)
            {
                var towardCamera = camera.transform.position - callout.transform.position;
                if (towardCamera.sqrMagnitude > 0.001f)
                    callout.transform.rotation = Quaternion.LookRotation(
                        towardCamera.normalized, Vector3.up);
            }

            var text = callout.AddComponent<TextMesh>();
            text.text = (delta > 0 ? "+" : string.Empty) + delta + "  " + label;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.fontSize = 42;
            text.characterSize = 0.055f;
            text.fontStyle = FontStyle.Bold;
            text.color = color;
            text.richText = false;

            var renderer = callout.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            callout.AddComponent<CommonspolyStatChangeCallout>().Configure(1.35f, 0.62f);
        }

        private void RenderGoodStateChanges(GameState state, GameState previousState)
        {
            if (previousState == null || previousState.Tiles == null || state.Tiles == null) return;
            foreach (var tile in state.Tiles)
            {
                var previousTile = previousState.Tiles.Find(candidate => candidate.Id == tile.Id);
                if (previousTile == null || previousTile.State == tile.State) continue;

                var color = tile.State == GoodState.Common
                    ? new Color(0.18f, 0.92f, 0.66f)
                    : tile.State == GoodState.Public
                        ? new Color(0.38f, 0.72f, 1f)
                        : new Color(1f, 0.56f, 0.24f);
                var message = GetGoodStateLabel(previousTile.State) + " → " +
                    GetGoodStateLabel(tile.State) + "\n" + CommonspolyBoardText.Name(tile);

                var position = new Vector3(
                    tile.X, boardHeight + 0.34f, tile.Z);
                PlayGoodStateCallout(position, message, color);
                SpawnBoardPulse(
                    new Vector3(tile.X, boardHeight * 0.5f + 0.025f, tile.Z),
                    color, Mathf.Max(tile.Width, tile.Depth) * 0.42f);
            }
        }

        private void RenderEnvironmentalEventChanges(GameState state, GameState previousState)
        {
            if (state == null) return;

            var crisis = state.ActiveCrisis;
            var previousCrisis = previousState != null ? previousState.ActiveCrisis : null;
            var previousCrisisId = previousCrisis != null ? previousCrisis.Id : null;
            var crisisChanged = previousCrisis != null &&
                (crisis == null || crisis.Id != previousCrisisId);
            if (crisisChanged)
            {
                var color = GetCrisisColor(previousCrisis.Severity);
                PlayEnvironmentalLifecycleCallout(
                    CommonspolyEnvironmentalText.Ui("environment.crisis.ended", "CRISIS FINALIZADA", "CRISIS ENDED"), CommonspolyEnvironmentalText.CrisisTitle(previousCrisis),
                    CommonspolyEnvironmentalText.Ui("environment.crisis.ended_description", "El acontecimiento colectivo ha concluido.", "The collective event has ended."), color);
            }

            if (crisis != null && !string.IsNullOrEmpty(crisis.Id) &&
                crisis.Id != previousCrisisId)
            {
                var severity = crisis.Severity == CrisisSeverity.Critical
                    ? CommonspolyEnvironmentalText.Ui("environment.crisis.critical", "CRISIS CRÍTICA", "CRITICAL CRISIS")
                    : crisis.Severity == CrisisSeverity.Opportunity
                        ? CommonspolyEnvironmentalText.Ui("environment.crisis.opportunity", "OPORTUNIDAD COLECTIVA", "COLLECTIVE OPPORTUNITY") : CommonspolyEnvironmentalText.Ui("environment.crisis.alert", "ALERTA COLECTIVA", "COLLECTIVE ALERT");
                var duration = Mathf.Max(0, crisis.TurnsRemaining);
                var affected = crisis.AffectsAllGoods
                    ? CommonspolyEnvironmentalText.Ui("environment.affects_all_goods", "Afecta a todos los bienes.", "Affects all goods.")
                    : crisis.AffectedGoodType.HasValue
                        ? CommonspolyEnvironmentalText.UiFormat("environment.affected_good", "Bien afectado: {0}.", "Affected good: {0}.", CommonspolyEnvironmentalText.GoodTypeName(crisis.AffectedGoodType.Value))
                        : string.Empty;
                var impact = CommonspolyEnvironmentalText.UiFormat("environment.impact.remaining", "{0} · {1} turnos restantes", "{0} · {1} turns remaining", severity, duration);
                if (!string.IsNullOrEmpty(affected)) impact += " · " + affected;
                PlayCardReveal(CommonspolyEnvironmentalText.Ui("environment.collective_event", "ACONTECIMIENTO COLECTIVO", "COLLECTIVE EVENT"), CommonspolyEnvironmentalText.CrisisTitle(crisis),
                    CommonspolyEnvironmentalText.CrisisDescription(crisis), impact, true);
                HighlightEnvironmentalTargets(state, null, null, null,
                    crisis.AffectedGoodType, crisis.AffectsAllGoods,
                    CommonspolyEnvironmentalText.Ui("environment.highlight.crisis", "CRISIS", "CRISIS"),
                    GetCrisisColor(crisis.Severity));
            }
            else if (crisis != null && previousCrisis != null &&
                crisis.Id == previousCrisisId &&
                crisis.TurnsRemaining != previousCrisis.TurnsRemaining)
            {
                var remaining = Mathf.Max(0, crisis.TurnsRemaining);
                var message = remaining == 1
                    ? CommonspolyEnvironmentalText.Ui("environment.crisis.last_turn", "ÚLTIMO TURNO DE CRISIS", "FINAL CRISIS TURN")
                    : CommonspolyEnvironmentalText.UiFormat("environment.crisis.active", "CRISIS EN CURSO · {0} TURNOS", "CRISIS ACTIVE · {0} TURNS", remaining);
                PlayEnvironmentalLifecycleCallout(message, CommonspolyEnvironmentalText.CrisisTitle(crisis),
                    CommonspolyEnvironmentalText.Ui("environment.crisis.active_description", "El efecto colectivo continúa activo.", "The collective effect remains active."), GetCrisisColor(crisis.Severity));
            }

            var weather = state.ActiveWeatherEvent;
            var previousWeather = previousState != null ? previousState.ActiveWeatherEvent : null;
            var previousWeatherId = previousWeather != null ? previousWeather.Id : null;
            var weatherChanged = previousWeather != null &&
                (weather == null || weather.Id != previousWeatherId);
            if (weatherChanged)
            {
                PlayEnvironmentalLifecycleCallout(
                    CommonspolyEnvironmentalText.Ui("environment.weather.ended", "EVENTO CLIMÁTICO FINALIZADO", "WEATHER EVENT ENDED"), CommonspolyEnvironmentalText.WeatherTitle(previousWeather),
                    CommonspolyEnvironmentalText.Ui("environment.weather.ended_description", "El fenómeno meteorológico ha concluido.", "The weather event has ended."),
                    GetWeatherColor(previousWeather.Severity));
            }

            if (weather != null && !string.IsNullOrEmpty(weather.Id) &&
                weather.Id != previousWeatherId)
            {
                var severity = weather.Severity == DynamicWeatherSeverity.Hazard
                    ? CommonspolyEnvironmentalText.Ui("environment.weather.hazard", "FENÓMENO ADVERSO", "HAZARDOUS WEATHER")
                    : weather.Severity == DynamicWeatherSeverity.Beneficial
                        ? CommonspolyEnvironmentalText.Ui("environment.weather.beneficial", "FENÓMENO FAVORABLE", "BENEFICIAL WEATHER") : CommonspolyEnvironmentalText.Ui("environment.weather.notice", "AVISO METEOROLÓGICO", "WEATHER NOTICE");
                var duration = Mathf.Max(0, weather.TurnsRemaining);
                var impact = CommonspolyEnvironmentalText.UiFormat("environment.impact.remaining", "{0} · {1} turnos restantes", "{0} · {1} turns remaining", severity, duration);
                var affectedTiles = CommonspolyEnvironmentalText.WeatherAffectedTiles(weather);
                if (!string.IsNullOrWhiteSpace(affectedTiles))
                    impact += " · " + CommonspolyEnvironmentalText.UiFormat(
                        "environment.tiles", "Casillas: {0}", "Tiles: {0}", affectedTiles);
                else
                {
                    var affectedGoods = CommonspolyEnvironmentalText.WeatherAffectedGoods(weather);
                    if (!string.IsNullOrWhiteSpace(affectedGoods))
                        impact += " · " + CommonspolyEnvironmentalText.UiFormat(
                            "environment.goods", "Bienes: {0}", "Goods: {0}", affectedGoods);
                }
                var weatherAlert = CommonspolyEnvironmentalText.WeatherAlert(weather);
                if (!string.IsNullOrWhiteSpace(weatherAlert))
                    impact += "\n" + weatherAlert;
                PlayCardReveal(CommonspolyEnvironmentalText.Ui("environment.weather.event", "EVENTO CLIMÁTICO", "WEATHER EVENT"), CommonspolyEnvironmentalText.WeatherTitle(weather),
                    CommonspolyEnvironmentalText.WeatherDescription(weather), impact, true);
                HighlightEnvironmentalTargets(state, weather.AffectedTileIds,
                    weather.AffectedTileNames, weather.AffectedGoodTypes,
                    null, false,
                    CommonspolyEnvironmentalText.Ui("environment.highlight.weather", "CLIMA", "WEATHER"),
                    GetWeatherColor(weather.Severity));
            }
            else if (weather != null && previousWeather != null &&
                weather.Id == previousWeatherId &&
                weather.TurnsRemaining != previousWeather.TurnsRemaining)
            {
                var remaining = Mathf.Max(0, weather.TurnsRemaining);
                var message = remaining == 1
                    ? CommonspolyEnvironmentalText.Ui("environment.weather.last_turn", "ÚLTIMO TURNO DE EVENTO CLIMÁTICO", "FINAL WEATHER EVENT TURN")
                    : CommonspolyEnvironmentalText.UiFormat("environment.weather.active", "CLIMA EN CURSO · {0} TURNOS", "WEATHER ACTIVE · {0} TURNS", remaining);
                PlayEnvironmentalLifecycleCallout(message, CommonspolyEnvironmentalText.WeatherTitle(weather),
                    CommonspolyEnvironmentalText.Ui("environment.weather.active_description", "El efecto meteorológico continúa activo.", "The weather effect remains active."), GetWeatherColor(weather.Severity));
            }
        }

        private void PlayEnvironmentalLifecycleCallout(
            string kicker, string title, string description, Color color)
        {
            if (!Application.isPlaying || _effectRoot == null) return;
            var position = new Vector3(0f, boardHeight + 1.12f, 0f);
            PlayGoodStateCallout(position,
                kicker + "\n" + LimitCardText(title, 34) + "\n" + description, color);
            SpawnBoardPulse(new Vector3(0f, boardHeight * 0.5f + 0.04f, 0f),
                color, 1.35f);
        }

        private static Color GetCrisisColor(CrisisSeverity severity)
        {
            return severity == CrisisSeverity.Critical
                ? new Color(1f, 0.30f, 0.22f)
                : severity == CrisisSeverity.Opportunity
                    ? new Color(0.22f, 0.92f, 0.60f)
                    : new Color(1f, 0.72f, 0.24f);
        }

        private static Color GetWeatherColor(DynamicWeatherSeverity severity)
        {
            return severity == DynamicWeatherSeverity.Hazard
                ? new Color(0.30f, 0.66f, 1f)
                : severity == DynamicWeatherSeverity.Beneficial
                    ? new Color(0.28f, 0.92f, 0.62f)
                    : new Color(1f, 0.78f, 0.30f);
        }

        private void HighlightEnvironmentalTargets(
            GameState state,
            List<int> affectedTileIds,
            List<string> affectedTileNames,
            List<GoodType> affectedGoodTypes,
            GoodType? singleGoodType,
            bool affectsAllGoods,
            string eventLabel,
            Color eventColor)
        {
            if (state == null || state.Tiles == null) return;

            var affectedIds = new HashSet<int>();
            foreach (var tile in state.Tiles)
            {
                if (tile == null || tile.GoodType == null) continue;
                var matches = affectsAllGoods ||
                    (singleGoodType.HasValue && tile.GoodType == singleGoodType);
                if (!matches && affectedTileIds != null)
                    matches = affectedTileIds.Contains(tile.Id);
                if (!matches && affectedTileNames != null)
                {
                    foreach (var name in affectedTileNames)
                    {
                        if (!string.IsNullOrEmpty(name) &&
                            string.Equals(name, tile.DisplayName, StringComparison.OrdinalIgnoreCase))
                        {
                            matches = true;
                            break;
                        }
                    }
                }
                if (!matches && affectedGoodTypes != null)
                    matches = affectedGoodTypes.Contains(tile.GoodType.Value);
                if (!matches) continue;

                affectedIds.Add(tile.Id);
                var tilePosition = new Vector3(tile.X, boardHeight + 0.30f, tile.Z);
                PlayGoodStateCallout(tilePosition, eventLabel + " · " + CommonspolyBoardText.Name(tile), eventColor);
                SpawnBoardPulse(
                    new Vector3(tile.X, boardHeight * 0.5f + 0.035f, tile.Z),
                    eventColor, Mathf.Max(tile.Width, tile.Depth) * 0.62f);
            }

            if (state.Players == null) return;
            foreach (var player in state.Players)
            {
                if (player == null || !affectedIds.Contains(player.Position)) continue;
                var tile = state.Tiles.Find(candidate => candidate != null &&
                    candidate.Id == player.Position);
                if (tile == null) continue;
                var playerColor = ParseColor(player.Color, eventColor);
                var tokenPosition = new Vector3(tile.X, tokenHeight + 0.38f, tile.Z);
                PlayGoodStateCallout(tokenPosition,
                    CommonspolyEnvironmentalText.UiFormat(
                        "environment.affected_participant",
                        "PARTICIPANTE AFECTADO · {0}",
                        "AFFECTED PARTICIPANT · {0}",
                        player.Name), playerColor);
                SpawnBoardPulse(
                    new Vector3(tile.X, tokenHeight * 0.48f, tile.Z),
                    playerColor, Mathf.Max(0.28f, tokenRadius * 2.2f));
            }
        }

        private static string GetGoodStateLabel(GoodState state)
        {
            switch (state)
            {
                case GoodState.Private: return "PRIVADO";
                case GoodState.Public: return "PÚBLICO";
                case GoodState.Common: return "COMÚN";
                default: return state.ToString().ToUpperInvariant();
            }
        }

        private void PlayGoodStateCallout(Vector3 localPosition, string message, Color color)
        {
            if (!Application.isPlaying || _effectRoot == null) return;

            var callout = new GameObject("Good State Change · " + message);
            callout.transform.SetParent(_effectRoot, false);
            callout.transform.localPosition = localPosition;

            var camera = Camera.main;
            if (camera != null)
            {
                var towardCamera = camera.transform.position - callout.transform.position;
                if (towardCamera.sqrMagnitude > 0.001f)
                    callout.transform.rotation = Quaternion.LookRotation(
                        towardCamera.normalized, Vector3.up);
            }

            var text = callout.AddComponent<TextMesh>();
            text.text = message;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.fontSize = 32;
            text.characterSize = 0.048f;
            text.fontStyle = FontStyle.Bold;
            text.color = color;
            text.richText = false;

            var renderer = callout.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            callout.AddComponent<CommonspolyStatChangeCallout>().Configure(1.55f, 0.72f);
        }

        public void PlayCardReveal(string kicker, string title, string description,
            string impact, bool isGlobal)
        {
            if (!Application.isPlaying || _effectRoot == null) return;

            var card = GameObject.CreatePrimitive(PrimitiveType.Cube);
            card.name = isGlobal ? "Global Event Card Reveal" : "Situation Card Reveal";
            card.transform.SetParent(_effectRoot, false);
            card.transform.localPosition = new Vector3(0f, boardHeight + 1.95f, 0f);
            card.transform.localScale = new Vector3(4.65f, 2.35f, 0.12f);
            var collider = card.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            var renderer = card.GetComponent<Renderer>();
            renderer.sharedMaterial = GetMaterial(
                isGlobal ? "global_card_reveal" : "situation_card_reveal",
                isGlobal ? new Color(0.12f, 0.30f, 0.42f) : new Color(0.30f, 0.20f, 0.38f));
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            var camera = Camera.main;
            if (camera != null)
            {
                var towardCamera = camera.transform.position - card.transform.position;
                if (towardCamera.sqrMagnitude > 0.001f)
                    card.transform.rotation = Quaternion.LookRotation(towardCamera.normalized, Vector3.up);
            }

            var labels = new List<TextMesh>();
            AddCardRevealText(card.transform, labels, "KICKER",
                (kicker ?? string.Empty).ToUpperInvariant(), new Vector3(-2.12f, 0.78f, 0.075f),
                28, 0.045f, new Color(0.70f, 0.91f, 1f));
            AddCardRevealText(card.transform, labels, "TITLE",
                LimitCardText(title, 42), new Vector3(-2.12f, 0.34f, 0.075f),
                48, 0.060f, Color.white);
            AddCardRevealText(card.transform, labels, "DESCRIPTION",
                LimitCardText(description, 118), new Vector3(-2.12f, -0.12f, 0.075f),
                28, 0.043f, new Color(0.91f, 0.94f, 0.96f));
            if (!string.IsNullOrWhiteSpace(impact))
                AddCardRevealText(card.transform, labels, "IMPACT",
                    "IMPACTO: " + LimitCardText(impact, 76),
                    new Vector3(-2.12f, -0.72f, 0.075f), 24, 0.038f,
                    new Color(1f, 0.83f, 0.42f));

            var animation = card.AddComponent<CommonspolyCardRevealEffect>();
            animation.Configure(labels.ToArray(), isGlobal ? 2.0f : 1.7f);
        }

        private static void AddCardRevealText(Transform parent, List<TextMesh> labels,
            string objectName, string value, Vector3 localPosition,
            int fontSize, float characterSize, Color color)
        {
            var labelObject = new GameObject(objectName);
            labelObject.transform.SetParent(parent, false);
            labelObject.transform.localPosition = localPosition;
            labelObject.transform.localRotation = Quaternion.identity;
            var label = labelObject.AddComponent<TextMesh>();
            label.text = value ?? string.Empty;
            label.anchor = TextAnchor.MiddleLeft;
            label.alignment = TextAlignment.Left;
            label.fontSize = fontSize;
            label.characterSize = characterSize;
            label.color = color;
            label.richText = false;
            labels.Add(label);
        }

        private static string LimitCardText(string value, int maxLength)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            var normalized = value.Replace("\\r", " ").Replace("\\n", " ").Trim();
            if (normalized.Length <= maxLength) return normalized;
            return normalized.Substring(0, Mathf.Max(1, maxLength - 1)).TrimEnd() + "…";
        }

        public void PlayDiceRoll(int diceValue)
        {
            if (!Application.isPlaying || _effectRoot == null) return;

            var callout = new GameObject("Dice Roll Callout");
            callout.transform.SetParent(_effectRoot, false);
            callout.transform.localPosition = new Vector3(0f, boardHeight + 1.05f, 0f);
            callout.transform.localRotation = Quaternion.identity;

            var label = callout.AddComponent<TextMesh>();
            label.text = "DADO  ·  " + Mathf.Max(1, diceValue);
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.fontSize = 72;
            label.characterSize = 0.10f;
            label.fontStyle = FontStyle.Bold;
            label.color = new Color(1f, 0.88f, 0.34f);

            var renderer = callout.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            callout.AddComponent<CommonspolyDiceCallout>();
        }

        private void SpawnBoardPulse(Vector3 localPosition, Color color, float radius)
        {
            if (!Application.isPlaying || _effectRoot == null) return;
            var pulse = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pulse.name = "Transient Board Pulse";
            pulse.transform.SetParent(_effectRoot, false);
            pulse.transform.localPosition = localPosition;
            pulse.transform.localScale = new Vector3(0.12f, 0.012f, 0.12f);
            var collider = pulse.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            var renderer = pulse.GetComponent<Renderer>();
            renderer.sharedMaterial = GetMaterial(
                "effect_pulse_" + ColorUtility.ToHtmlStringRGB(color), color);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var animation = pulse.AddComponent<CommonspolyBoardPulseEffect>();
            animation.Play(Mathf.Max(0.22f, radius * 0.30f), Mathf.Max(0.45f, radius * 2f));
        }

        private static void CreateTokenPart(
            Transform parent, PrimitiveType primitive, string objectName,
            Vector3 localPosition, Vector3 localScale, Material material, bool castShadows)
        {
            var part = GameObject.CreatePrimitive(primitive);
            part.name = objectName;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPosition;
            part.transform.localScale = localScale;

            var collider = part.GetComponent<Collider>();
            if (collider != null)
            {
                if (Application.isPlaying) Destroy(collider);
                else DestroyImmediate(collider);
            }

            var renderer = part.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = castShadows
                ? UnityEngine.Rendering.ShadowCastingMode.On
                : UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = castShadows;
        }

        private void CreateCenterDecoration(List<BoardTile> tiles)
        {
            if (tiles != null && tiles.Count > 0)
            {
                var minX = float.PositiveInfinity;
                var maxX = float.NegativeInfinity;
                var minZ = float.PositiveInfinity;
                var maxZ = float.NegativeInfinity;
                foreach (var tile in tiles)
                {
                    var radius = Mathf.Sqrt(tile.Width * tile.Width + tile.Depth * tile.Depth) * 0.5f;
                    minX = Mathf.Min(minX, tile.X - radius);
                    maxX = Mathf.Max(maxX, tile.X + radius);
                    minZ = Mathf.Min(minZ, tile.Z - radius);
                    maxZ = Mathf.Max(maxZ, tile.Z + radius);
                }

                var foundation = GameObject.CreatePrimitive(PrimitiveType.Cube);
                foundation.name = "Board Foundation";
                foundation.transform.SetParent(_tileRoot, false);
                foundation.transform.localPosition = new Vector3(
                    (minX + maxX) * 0.5f, -boardHeight * 0.95f, (minZ + maxZ) * 0.5f);
                foundation.transform.localScale = new Vector3(
                    maxX - minX + 0.55f, 0.18f, maxZ - minZ + 0.55f);
                var foundationCollider = foundation.GetComponent<Collider>();
                if (foundationCollider != null) Destroy(foundationCollider);
                var foundationRenderer = foundation.GetComponent<Renderer>();
                foundationRenderer.sharedMaterial = GetMaterial(
                    "board_foundation", new Color(0.025f, 0.055f, 0.062f));
                foundationRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                foundationRenderer.receiveShadows = true;
            }

            var platform = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            platform.name = "Agora Central Platform";
            platform.transform.SetParent(_tileRoot, false);
            platform.transform.localPosition = new Vector3(0f, -boardHeight * 0.65f, 0f);
            platform.transform.localScale = new Vector3(3.2f, 0.12f, 3.2f);
            var collider = platform.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            platform.GetComponent<Renderer>().sharedMaterial =
                GetMaterial("agora_platform", new Color(0.07f, 0.18f, 0.17f));
        }

        private void CreateEnvironmentalStatusPlaque(GameState state)
        {
            if (state == null) return;
            var crisis = state.ActiveCrisis;
            var weather = state.ActiveWeatherEvent;
            if (crisis == null && weather == null) return;

            var lines = new List<string>();
            var statusColor = new Color(0.22f, 0.82f, 0.68f);
            if (crisis != null)
            {
                var label = crisis.Severity == CrisisSeverity.Critical
                    ? CommonspolyEnvironmentalText.Ui("environment.crisis.critical", "CRISIS CRÍTICA", "CRITICAL CRISIS")
                    : crisis.Severity == CrisisSeverity.Opportunity
                        ? CommonspolyEnvironmentalText.Ui("environment.crisis.opportunity", "OPORTUNIDAD COLECTIVA", "COLLECTIVE OPPORTUNITY") : CommonspolyEnvironmentalText.Ui("environment.crisis.alert", "ALERTA COLECTIVA", "COLLECTIVE ALERT");
                lines.Add(CommonspolyEnvironmentalText.UiFormat(
                    "environment.status_line",
                    "{0} · {1} · {2} turnos",
                    "{0} · {1} · {2} turns",
                    label,
                    LimitCardText(CommonspolyEnvironmentalText.CrisisTitle(crisis), 30),
                    Mathf.Max(0, crisis.TurnsRemaining)));
                statusColor = GetCrisisColor(crisis.Severity);
            }
            if (weather != null)
            {
                var label = weather.Severity == DynamicWeatherSeverity.Hazard
                    ? CommonspolyEnvironmentalText.Ui("environment.weather.status_hazard", "CLIMA ADVERSO", "HAZARDOUS WEATHER")
                    : weather.Severity == DynamicWeatherSeverity.Beneficial
                        ? CommonspolyEnvironmentalText.Ui("environment.weather.status_beneficial", "CLIMA FAVORABLE", "BENEFICIAL WEATHER") : CommonspolyEnvironmentalText.Ui("environment.weather.status_notice", "AVISO CLIMÁTICO", "WEATHER NOTICE");
                lines.Add(CommonspolyEnvironmentalText.UiFormat(
                    "environment.status_line",
                    "{0} · {1} · {2} turnos",
                    "{0} · {1} · {2} turns",
                    label,
                    LimitCardText(CommonspolyEnvironmentalText.WeatherTitle(weather), 30),
                    Mathf.Max(0, weather.TurnsRemaining)));
                if (crisis == null) statusColor = GetWeatherColor(weather.Severity);
            }

            var plaque = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plaque.name = "Active Environmental Events";
            plaque.transform.SetParent(_tileRoot, false);
            plaque.transform.localPosition = new Vector3(0f, boardHeight + 0.58f, -0.05f);
            plaque.transform.localScale = new Vector3(4.25f, 0.16f + lines.Count * 0.13f, 0.10f);
            var collider = plaque.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            var renderer = plaque.GetComponent<Renderer>();
            renderer.sharedMaterial = GetMaterial("environmental_status_plaque",
                new Color(0.035f, 0.075f, 0.085f));
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            var textObject = new GameObject("Environmental Status Text");
            textObject.transform.SetParent(plaque.transform, false);
            textObject.transform.localPosition = new Vector3(-1.98f, 0f, -0.56f);
            textObject.transform.localRotation = Quaternion.identity;
            textObject.transform.localScale = Vector3.one * 0.10f;
            var text = textObject.AddComponent<TextMesh>();
            text.text = string.Join("\\n", lines.ToArray());
            text.anchor = TextAnchor.MiddleLeft;
            text.alignment = TextAlignment.Left;
            text.fontSize = 40;
            text.characterSize = 0.10f;
            text.fontStyle = FontStyle.Bold;
            text.color = statusColor;
            text.richText = false;
        }

        private Material GetTileMaterial(BoardTile tile)
        {
            if (tile.Category == TileCategory.AgoraCenter)
                return GetMaterial("agora", new Color(0.08f, 0.48f, 0.39f));

            if (tile.Category == TileCategory.InalienableCommon)
                return GetMaterial("inalienable", new Color(0.86f, 0.30f, 0.54f));

            if (tile.Category == TileCategory.Situation)
                return GetMaterial("situation", new Color(0.24f, 0.42f, 0.72f));

            if (tile.Category == TileCategory.Special || tile.Category == TileCategory.Corner)
                return GetMaterial("special", new Color(0.78f, 0.58f, 0.22f));

            switch (tile.State)
            {
                case GoodState.Common: return GetMaterial("common", new Color(0.12f, 0.15f, 0.16f));
                case GoodState.Public: return GetMaterial("public", new Color(0.48f, 0.54f, 0.57f));
                default: return GetMaterial("private", new Color(0.91f, 0.91f, 0.86f));
            }
        }

        private Material GetMaterial(string key, Color color)
        {
            if (_materials.TryGetValue(key, out var material) && material != null)
                return material;

            var hasScriptablePipeline = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null;
            var shader = hasScriptablePipeline
                ? Shader.Find("Universal Render Pipeline/Lit")
                : Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Standard");
            material = new Material(shader) { name = "Commonspoly_" + key };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            else if (material.HasProperty("_Color")) material.SetColor("_Color", color);

            // Keep a restrained, readable finish across Built-in and URP shaders.
            var isHighlight = key.IndexOf("highlight", StringComparison.Ordinal) >= 0;
            var isPulse = key.StartsWith("effect_pulse_", StringComparison.Ordinal);
            var isToken = key.StartsWith("player_", StringComparison.Ordinal) ||
                          key.StartsWith("speculator", StringComparison.Ordinal) ||
                          key == "token_base";
            var metallic = isToken ? 0.22f : (key == "board_foundation" ? 0.12f : 0.06f);
            var smoothness = isToken ? 0.52f : (isHighlight ? 0.72f : 0.38f);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);
            if ((isHighlight || isPulse) && material.HasProperty("_EmissionColor"))
            {
                material.SetColor("_EmissionColor", color * 0.32f);
                material.EnableKeyword("_EMISSION");
            }

            _materials[key] = material;
            return material;
        }

        private static Color ParseColor(string html, Color fallback)
        {
            return ColorUtility.TryParseHtmlString(html, out var color) ? color : fallback;
        }

        private static void ClearChildren(Transform root)
        {
            for (var i = root.childCount - 1; i >= 0; i--)
            {
                var child = root.GetChild(i);
                if (Application.isPlaying) Destroy(child.gameObject);
                else DestroyImmediate(child.gameObject);
            }
        }

        private void OnDestroy()
        {
            foreach (var material in _materials.Values)
                if (material != null)
                {
                    if (Application.isPlaying) Destroy(material);
                    else DestroyImmediate(material);
                }
            _materials.Clear();
        }
    }
}
