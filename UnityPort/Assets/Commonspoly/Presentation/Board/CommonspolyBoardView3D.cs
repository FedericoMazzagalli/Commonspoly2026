using System.Collections.Generic;
using Commonspoly.Core.Data;
using Commonspoly.Core.Domain;
using UnityEngine;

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

        private readonly Dictionary<string, Material> _materials = new Dictionary<string, Material>();
        private Transform _tileRoot;
        private Transform _tokenRoot;
        private Transform _speculatorRoot;
        private GameState _lastState;

        public void Render(GameState state)
        {
            if (state == null || state.Tiles == null) return;
            var previousState = _lastState;
            EnsureRoots();
            ClearChildren(_tileRoot);
            ClearChildren(_tokenRoot);
            ClearChildren(_speculatorRoot);

            foreach (var tile in state.Tiles)
                CreateTile(tile);

            CreateActiveTileHighlight(state);

            if (state.Players != null)
                for (var i = 0; i < state.Players.Count; i++)
                    CreatePlayerToken(state, state.Players[i], i, previousState);

            if (state.Speculators != null)
                for (var i = 0; i < state.Speculators.Count; i++)
                    CreateSpeculatorToken(state, state.Speculators[i], i);

            CreateCenterDecoration();
            _lastState = state;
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
        }

        private void CreateTile(BoardTile tile)
        {
            var tileObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tileObject.name = tile.Id.ToString("00") + "_" + tile.Code;
            tileObject.transform.SetParent(_tileRoot, false);
            tileObject.transform.localPosition = new Vector3(tile.X, 0f, tile.Z);
            tileObject.transform.localRotation = Quaternion.Euler(0f, tile.Rotation, 0f);
            tileObject.transform.localScale = new Vector3(
                Mathf.Max(0.2f, tile.Width),
                boardHeight,
                Mathf.Max(0.2f, tile.Depth));

            if (!generateColliders)
            {
                var collider = tileObject.GetComponent<Collider>();
                if (collider != null) Destroy(collider);
            }

            var renderer = tileObject.GetComponent<Renderer>();
            renderer.sharedMaterial = GetTileMaterial(tile);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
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
            text.text = tile.DisplayName;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.fontSize = 48;
            text.characterSize = 0.12f;
            text.color = new Color(0.08f, 0.1f, 0.13f);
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
                tile.X, tokenHeight * 0.5f + boardHeight, tile.Z) + offset;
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
                            previousTile.X, tokenHeight * 0.5f + boardHeight, previousTile.Z) + offset;
                        shouldAnimate = true;
                    }
                }
            }

            var token = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            token.name = "Token_" + player.Id;
            token.transform.SetParent(_tokenRoot, false);
            token.transform.localPosition = startPosition;
            token.transform.localScale = new Vector3(tokenRadius, tokenHeight * 0.5f, tokenRadius);

            var collider = token.GetComponent<Collider>();
            if (collider != null) Destroy(collider);

            var renderer = token.GetComponent<Renderer>();
            renderer.sharedMaterial = GetMaterial("player_" + player.Id, ParseColor(player.Color, Color.cyan));
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows = true;

            if (shouldAnimate)
            {
                var motion = token.AddComponent<CommonspolyTokenMotion>();
                motion.Play(targetPosition, tokenMoveDuration, tokenMoveArcHeight);
            }
        }

        private void CreateSpeculatorToken(GameState state, SpeculatorState speculator, int speculatorIndex)
        {
            var tile = state.Tiles.Find(t => t.Id == speculator.Position);
            if (tile == null) return;

            var angle = (speculatorIndex + 0.5f) * Mathf.PI * 2f /
                        Mathf.Max(1, state.Speculators.Count);
            var offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 0.78f;

            var token = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            token.name = "Speculator_" + speculator.Id;
            token.transform.SetParent(_speculatorRoot, false);
            token.transform.localPosition = new Vector3(tile.X, boardHeight + 0.34f, tile.Z) + offset;
            token.transform.localScale = Vector3.one * 0.46f;

            var collider = token.GetComponent<Collider>();
            if (collider != null) Destroy(collider);

            var fallback = speculatorIndex % 2 == 0
                ? new Color(0.88f, 0.20f, 0.12f)
                : new Color(0.36f, 0.12f, 0.48f);
            var visualColor = ParseColor(speculator.Color, fallback);
            // The source catalog uses neutral white placeholder colors for speculators.
            // Give those placeholders a clear antagonist color in the Unity board view.
            if (visualColor.grayscale > 0.82f)
                visualColor = fallback;

            var renderer = token.GetComponent<Renderer>();
            renderer.sharedMaterial = GetMaterial("speculator_" + speculator.Id, visualColor);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows = true;
        }

        private void CreateCenterDecoration()
        {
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
