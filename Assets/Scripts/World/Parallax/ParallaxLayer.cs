using UnityEngine;

namespace Isotope.World.Parallax
{
    /// <summary>
    /// Controls a single 2D parallax background or foreground layer.
    /// Supports per-axis parallax factors, vertical drift clamping so sprite top/bottom edges
    /// are never exposed, and 5-wide seamless horizontal tiling (-2w, -1w, 0, +1w, +2w) in Edit & Play Mode.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class ParallaxLayer : MonoBehaviour
    {
        private static readonly string[] LegacyCloneNames = { "LeftTile", "RightTile" };
        private static readonly (string Name, int Step)[] TileDefinitions =
        {
            ("Tile_L2", -2),
            ("Tile_L1", -1),
            ("Tile_R1",  1),
            ("Tile_R2",  2)
        };

        [Header("Parallax Settings")]
        [Tooltip("0 = fixed in world space (gameplay plane), 1 = locked to camera (infinitely far), < 0 = foreground.")]
        [SerializeField] private Vector2 parallaxFactor = new Vector2(0.5f, 0.2f);

        [Tooltip("Optional vertical offset relative to the camera's vertical center.")]
        [SerializeField] private float verticalOffset;

        [Tooltip("Maximum vertical drift around (cameraY + verticalOffset) so climbing or dropping never exposes sprite top/bottom edges.")]
        [SerializeField] private float maxVerticalDrift = 2.5f;

        [Header("Infinite Tiling")]
        [Tooltip("Automatically maintains 4 horizontal tile clones (-2w, -1w, +1w, +2w) and wraps seamlessly around cameraPosition.x.")]
        [SerializeField] private bool infiniteHorizontal = true;

        private SpriteRenderer _spriteRenderer;
        private float _spriteWorldWidth;
        private float _spriteWorldHeight;
        private bool _initialized;

        public Vector2 ParallaxFactor
        {
            get => parallaxFactor;
            set => parallaxFactor = value;
        }

        public float VerticalOffset
        {
            get => verticalOffset;
            set => verticalOffset = value;
        }

        public float MaxVerticalDrift
        {
            get => maxVerticalDrift;
            set => maxVerticalDrift = Mathf.Max(0f, value);
        }

        public bool InfiniteHorizontal
        {
            get => infiniteHorizontal;
            set => infiniteHorizontal = value;
        }

        public float SpriteWorldWidth => _spriteWorldWidth;

        private void Awake()
        {
            Initialize();
        }

        private void OnEnable()
        {
            Initialize();
        }

        /// <summary>
        /// Initializes sprite world dimensions and ensures the 4 horizontal tile clones
        /// (<c>Tile_L2</c>, <c>Tile_L1</c>, <c>Tile_R1</c>, <c>Tile_R2</c>) exist if <see cref="infiniteHorizontal"/> is enabled.
        /// </summary>
        public void Initialize()
        {
            _spriteRenderer = GetComponent<SpriteRenderer>();
            RefreshSpriteMetrics();

            if (infiniteHorizontal && _spriteWorldWidth > 0.001f)
            {
                EnsureEditorTiles(_spriteWorldWidth);
            }

            _initialized = true;
        }

        /// <summary>
        /// Creates or updates 4 horizontal child tile clones (<c>Tile_L2</c>, <c>Tile_L1</c>, <c>Tile_R1</c>, <c>Tile_R2</c>
        /// at <c>-2w, -1w, +1w, +2w</c>) so a 32-unit wide parallax sprite spans 160 units immediately in Edit Mode Scene View
        /// and wraps seamlessly in Play Mode.
        /// </summary>
        /// <param name="spriteWidth">World-space width of a single tile. If &lt;= 0, measured automatically from the SpriteRenderer.</param>
        public void EnsureEditorTiles(float spriteWidth = 0f)
        {
            if (_spriteRenderer == null)
            {
                _spriteRenderer = GetComponent<SpriteRenderer>();
            }

            RefreshSpriteMetrics();

            float width = spriteWidth > 0.001f ? spriteWidth : _spriteWorldWidth;
            if (width <= 0.001f || _spriteRenderer == null || _spriteRenderer.sprite == null)
            {
                return;
            }

            _spriteWorldWidth = width;

            CleanupLegacyClones();

            for (int i = 0; i < TileDefinitions.Length; i++)
            {
                (string cloneName, int step) = TileDefinitions[i];
                SyncOrCreateHorizontalClone(cloneName, step * width);
            }
        }

        /// <summary>
        /// Moves the layer by the scaled camera delta, wraps horizontally around <paramref name="cameraPosition"/>,
        /// and clamps vertical drift so top/bottom sprite edges are never exposed.
        /// </summary>
        public void ApplyParallax(Vector3 cameraDelta, Vector3 cameraPosition)
        {
            ApplyParallax(cameraDelta, cameraPosition, 0f);
        }

        /// <summary>
        /// Moves the layer by the scaled camera delta, wraps horizontally around <paramref name="cameraPosition"/>,
        /// and clamps vertical drift against both <see cref="maxVerticalDrift"/> and the camera orthographic half-height.
        /// </summary>
        public void ApplyParallax(Vector3 cameraDelta, Vector3 cameraPosition, float cameraOrthoSize)
        {
            if (!_initialized || _spriteWorldWidth <= 0.001f)
            {
                Initialize();
            }

            Vector3 currentPos = transform.position;
            Vector3 targetPos = currentPos;

            targetPos.x += cameraDelta.x * parallaxFactor.x;
            targetPos.y += cameraDelta.y * parallaxFactor.y;

            if (infiniteHorizontal && _spriteWorldWidth > 0.001f)
            {
                float distanceFromCamera = cameraPosition.x - targetPos.x;
                if (Mathf.Abs(distanceFromCamera) >= _spriteWorldWidth)
                {
                    float snapSteps = Mathf.Round(distanceFromCamera / _spriteWorldWidth);
                    targetPos.x += snapSteps * _spriteWorldWidth;
                }
            }

            targetPos.y = ClampVerticalPosition(targetPos.y, cameraPosition.y, cameraOrthoSize);

            if ((targetPos - currentPos).sqrMagnitude > 1e-8f)
            {
                transform.position = targetPos;
            }
        }

        /// <summary>
        /// Ensures the layer is wrapped within horizontal range and vertical drift bounds of the camera
        /// without dirtying the transform if it is already cleanly positioned.
        /// </summary>
        public void EnsureAlignedWithCamera(Vector3 cameraPosition, float cameraOrthoSize = 0f)
        {
            if (!_initialized || _spriteWorldWidth <= 0.001f)
            {
                Initialize();
            }

            Vector3 currentPos = transform.position;
            Vector3 targetPos = currentPos;

            if (infiniteHorizontal && _spriteWorldWidth > 0.001f)
            {
                float distanceFromCamera = cameraPosition.x - targetPos.x;
                if (Mathf.Abs(distanceFromCamera) >= _spriteWorldWidth)
                {
                    float snapSteps = Mathf.Round(distanceFromCamera / _spriteWorldWidth);
                    targetPos.x += snapSteps * _spriteWorldWidth;
                }
            }

            float anchorY = cameraPosition.y + verticalOffset;
            float allowedDrift = Mathf.Max(0f, maxVerticalDrift);
            if (Mathf.Abs(targetPos.y - anchorY) > allowedDrift)
            {
                // If initially placed outside the camera's drift band (e.g. world origin while camera is at y=4),
                // center cleanly on anchorY so full upward & downward parallax travel is available.
                targetPos.y = anchorY;
            }
            targetPos.y = ClampVerticalPosition(targetPos.y, cameraPosition.y, cameraOrthoSize);

            if ((targetPos - currentPos).sqrMagnitude > 1e-8f)
            {
                transform.position = targetPos;
            }
        }

        private float ClampVerticalPosition(float layerY, float cameraY, float cameraOrthoSize)
        {
            float anchorY = cameraY + verticalOffset;
            float allowedDrift = Mathf.Max(0f, maxVerticalDrift);
            float clampedY = Mathf.Clamp(layerY, anchorY - allowedDrift, anchorY + allowedDrift);

            if (cameraOrthoSize > 0.001f && _spriteWorldHeight > cameraOrthoSize * 2f)
            {
                float safeFrustumMargin = Mathf.Max(0f, (_spriteWorldHeight * 0.5f) - cameraOrthoSize - 0.05f);
                clampedY = Mathf.Clamp(clampedY, cameraY - safeFrustumMargin, cameraY + safeFrustumMargin);
            }

            return clampedY;
        }

        private void RefreshSpriteMetrics()
        {
            if (_spriteRenderer == null || _spriteRenderer.sprite == null)
            {
                return;
            }

            Sprite sprite = _spriteRenderer.sprite;
            float ppu = sprite.pixelsPerUnit > 0.001f ? sprite.pixelsPerUnit : 32f;
            float scaleX = Mathf.Approximately(transform.lossyScale.x, 0f) ? 1f : Mathf.Abs(transform.lossyScale.x);
            float scaleY = Mathf.Approximately(transform.lossyScale.y, 0f) ? 1f : Mathf.Abs(transform.lossyScale.y);

            // Use exact rect/PPU dimensions so alpha-cutout sprites with sparse edges still tile seamlessly with zero gap
            _spriteWorldWidth = (sprite.rect.width / ppu) * scaleX;
            _spriteWorldHeight = (sprite.rect.height / ppu) * scaleY;

            if (_spriteWorldWidth <= 0.001f)
            {
                _spriteWorldWidth = _spriteRenderer.bounds.size.x;
            }
            if (_spriteWorldHeight <= 0.001f)
            {
                _spriteWorldHeight = _spriteRenderer.bounds.size.y;
            }
        }

        private void CleanupLegacyClones()
        {
            for (int i = 0; i < LegacyCloneNames.Length; i++)
            {
                Transform legacy = transform.Find(LegacyCloneNames[i]);
                if (legacy != null)
                {
                    if (Application.isPlaying)
                    {
                        Destroy(legacy.gameObject);
                    }
                    else
                    {
                        DestroyImmediate(legacy.gameObject);
                    }
                }
            }
        }

        private void SyncOrCreateHorizontalClone(string cloneName, float worldOffsetX)
        {
            float scaleX = Mathf.Approximately(transform.lossyScale.x, 0f) ? 1f : transform.lossyScale.x;
            Vector3 targetLocalPos = new Vector3(worldOffsetX / scaleX, 0f, 0f);

            Transform existing = transform.Find(cloneName);
            GameObject cloneGo;
            SpriteRenderer cloneRenderer;

            if (existing != null)
            {
                cloneGo = existing.gameObject;
                cloneRenderer = cloneGo.GetComponent<SpriteRenderer>();
                if (cloneRenderer == null)
                {
                    cloneRenderer = cloneGo.AddComponent<SpriteRenderer>();
                }
            }
            else
            {
                cloneGo = new GameObject(cloneName);
                cloneGo.transform.SetParent(transform, false);
                cloneGo.transform.localPosition = targetLocalPos;
                cloneGo.transform.localRotation = Quaternion.identity;
                cloneGo.transform.localScale = Vector3.one;
                cloneRenderer = cloneGo.AddComponent<SpriteRenderer>();
            }

            if ((cloneGo.transform.localPosition - targetLocalPos).sqrMagnitude > 1e-8f)
            {
                cloneGo.transform.localPosition = targetLocalPos;
            }
            if (cloneGo.transform.localRotation != Quaternion.identity)
            {
                cloneGo.transform.localRotation = Quaternion.identity;
            }
            if ((cloneGo.transform.localScale - Vector3.one).sqrMagnitude > 1e-8f)
            {
                cloneGo.transform.localScale = Vector3.one;
            }

            if (cloneRenderer.sprite != _spriteRenderer.sprite)
            {
                cloneRenderer.sprite = _spriteRenderer.sprite;
            }
            if (cloneRenderer.color != _spriteRenderer.color)
            {
                cloneRenderer.color = _spriteRenderer.color;
            }
            if (cloneRenderer.flipX != _spriteRenderer.flipX)
            {
                cloneRenderer.flipX = _spriteRenderer.flipX;
            }
            if (cloneRenderer.flipY != _spriteRenderer.flipY)
            {
                cloneRenderer.flipY = _spriteRenderer.flipY;
            }
            if (cloneRenderer.sortingLayerID != _spriteRenderer.sortingLayerID)
            {
                cloneRenderer.sortingLayerID = _spriteRenderer.sortingLayerID;
            }
            if (cloneRenderer.sortingOrder != _spriteRenderer.sortingOrder)
            {
                cloneRenderer.sortingOrder = _spriteRenderer.sortingOrder;
            }
            if (cloneRenderer.sharedMaterial != _spriteRenderer.sharedMaterial)
            {
                cloneRenderer.sharedMaterial = _spriteRenderer.sharedMaterial;
            }
            if (cloneRenderer.drawMode != _spriteRenderer.drawMode)
            {
                cloneRenderer.drawMode = _spriteRenderer.drawMode;
            }
            if (cloneRenderer.drawMode != SpriteDrawMode.Simple && cloneRenderer.size != _spriteRenderer.size)
            {
                cloneRenderer.size = _spriteRenderer.size;
            }
        }
    }
}
