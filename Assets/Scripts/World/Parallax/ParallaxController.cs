using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Isotope.World.Parallax
{
    /// <summary>
    /// Coordinates camera delta tracking and updates all registered <see cref="ParallaxLayer"/>s
    /// after CinemachineBrain (<c>DefaultExecutionOrder(2000)</c>) AND right before URP renders
    /// (<see cref="RenderPipelineManager.beginCameraRendering"/>) for zero 1-frame lag in Play &amp; Edit Mode.
    /// </summary>
    [ExecuteAlways]
    [DefaultExecutionOrder(2000)]
    [DisallowMultipleComponent]
    public class ParallaxController : MonoBehaviour
    {
        [Header("Camera Tracking")]
        [Tooltip("Target camera transform to track. Falls back to Camera.main if unassigned.")]
        [SerializeField] private Transform cameraTransform;

        [Header("Layers")]
        [Tooltip("Optional explicit layer list. If empty, all ParallaxLayer children are collected automatically.")]
        [SerializeField] private List<ParallaxLayer> layers = new List<ParallaxLayer>();

        private Camera _cachedCamera;
        private Vector3 _previousCameraPosition;
        private bool _hasPreviousPosition;

        public Transform CameraTransform
        {
            get => cameraTransform;
            set
            {
                cameraTransform = value;
                _cachedCamera = cameraTransform != null ? cameraTransform.GetComponent<Camera>() : null;
                ResetCameraTracking();
            }
        }

        private void Awake()
        {
            ResolveCamera();
            RefreshLayers();
        }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;

            ResolveCamera();
            RefreshLayers();
            ResetCameraTracking();

            if (cameraTransform != null)
            {
                AlignLayersWithoutDirtying();
            }
        }

        private void Start()
        {
            ResolveCamera();
            ResetCameraTracking();
            if (cameraTransform != null)
            {
                AlignLayersWithoutDirtying();
            }
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
        }

        private void LateUpdate()
        {
            UpdateParallaxToCurrentCamera();
        }

        private void OnBeginCameraRendering(ScriptableRenderContext context, Camera renderingCamera)
        {
            if (renderingCamera == null)
            {
                return;
            }

            if (cameraTransform == null)
            {
                // Only auto-bind to Camera.main, never SceneView or Preview cameras
                Camera mainCam = Camera.main;
                if (mainCam == null || renderingCamera != mainCam)
                {
                    return;
                }

                cameraTransform = mainCam.transform;
                _cachedCamera = mainCam;
            }
            else if (renderingCamera.transform != cameraTransform)
            {
                return;
            }

            UpdateParallaxToCurrentCamera();
        }

        private void UpdateParallaxToCurrentCamera()
        {
            if (cameraTransform == null)
            {
                ResolveCamera();
                if (cameraTransform == null)
                {
                    return;
                }
            }

            Vector3 currentCameraPosition = cameraTransform.position;

            if (!_hasPreviousPosition)
            {
                _previousCameraPosition = currentCameraPosition;
                _hasPreviousPosition = true;
                AlignLayersWithoutDirtying();
                return;
            }

            Vector3 cameraDelta = currentCameraPosition - _previousCameraPosition;

            // In Edit Mode (and Play Mode idle), if cameraTransform hasn't moved, do not touch transforms or dirty scene
            if (cameraDelta.sqrMagnitude <= 1e-10f)
            {
                return;
            }

            _previousCameraPosition = currentCameraPosition;

            float orthoSize = GetTrackedOrthoSize();

            for (int i = 0; i < layers.Count; i++)
            {
                ParallaxLayer layer = layers[i];
                if (layer != null && layer.isActiveAndEnabled)
                {
                    layer.ApplyParallax(cameraDelta, currentCameraPosition, orthoSize);
                }
            }
        }

        /// <summary>
        /// Collects child <see cref="ParallaxLayer"/> components if the explicit list is empty,
        /// and ensures all layers and their 4 horizontal editor tiles are initialized.
        /// </summary>
        public void RefreshLayers()
        {
            if (layers == null)
            {
                layers = new List<ParallaxLayer>();
            }

            layers.RemoveAll(l => l == null);

            if (layers.Count == 0)
            {
                GetComponentsInChildren(true, layers);
            }

            for (int i = 0; i < layers.Count; i++)
            {
                if (layers[i] != null)
                {
                    layers[i].Initialize();
                }
            }
        }

        /// <summary>
        /// Resets the stored previous camera position to prevent a jump on the next frame.
        /// </summary>
        public void ResetCameraTracking()
        {
            if (cameraTransform != null)
            {
                _previousCameraPosition = cameraTransform.position;
                _hasPreviousPosition = true;
            }
            else
            {
                _hasPreviousPosition = false;
            }
        }

        private void AlignLayersWithoutDirtying()
        {
            if (cameraTransform == null)
            {
                return;
            }

            Vector3 camPos = cameraTransform.position;
            float orthoSize = GetTrackedOrthoSize();

            for (int i = 0; i < layers.Count; i++)
            {
                ParallaxLayer layer = layers[i];
                if (layer != null && layer.isActiveAndEnabled)
                {
                    layer.EnsureAlignedWithCamera(camPos, orthoSize);
                }
            }
        }

        private float GetTrackedOrthoSize()
        {
            if (_cachedCamera == null && cameraTransform != null)
            {
                _cachedCamera = cameraTransform.GetComponent<Camera>();
            }

            if (_cachedCamera != null && _cachedCamera.orthographic)
            {
                return _cachedCamera.orthographicSize;
            }

            return 0f;
        }

        private void ResolveCamera()
        {
            if (cameraTransform != null)
            {
                if (_cachedCamera == null)
                {
                    _cachedCamera = cameraTransform.GetComponent<Camera>();
                }
                return;
            }

            Camera mainCamera = Camera.main;
            if (mainCamera != null)
            {
                cameraTransform = mainCamera.transform;
                _cachedCamera = mainCamera;
            }
        }
    }
}
