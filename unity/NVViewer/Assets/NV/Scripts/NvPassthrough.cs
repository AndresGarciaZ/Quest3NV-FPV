using UnityEngine;

namespace NV
{
    /// <summary>
    /// The Quest's own passthrough video as the background around the NV picture.
    ///
    /// Passthrough is a compositor layer drawn BEHIND the app (OVRPassthroughLayer is always an
    /// underlay). It shows wherever the eye camera clears to alpha 0: everywhere except the NV quad
    /// (opaque, alpha 1) and the HUD text. Created at runtime, so the scene needs no Meta SDK
    /// objects beyond OVRCameraRig. The APK must declare passthrough support: NvBuild sets
    /// OculusProjectConfig "Passthrough Support" to Supported, which adds the manifest feature.
    ///
    /// Opacity 0 looks fully black but keeps the layer running, so the Quest boundary can stay
    /// hidden. In the dark, passthrough is dim and grainy anyway; the
    /// headset needs no tracking for it.
    /// </summary>
    public class NvPassthrough : MonoBehaviour
    {
        OVRPassthroughLayer layer;
        float opacity = 1f;

        /// <summary>False if the headset or runtime can't do passthrough (HUD shows "n/a").</summary>
        public bool Supported { get; private set; } = true;
        /// <summary>True once the passthrough system is running.</summary>
        public bool Running => OVRManager.IsInsightPassthroughInitialized();
        public float Opacity => opacity;
        /// <summary>True while the system has agreed to hide the Quest boundary.</summary>
        public bool BoundaryHidden => OVRManager.instance != null && OVRManager.instance.isBoundaryVisibilitySuppressed;

        void Start()
        {
            var manager = OVRManager.instance != null ? OVRManager.instance : FindFirstObjectByType<OVRManager>();
            if (manager == null) { Supported = false; Debug.LogWarning("[NV] passthrough: no OVRManager"); return; }

            // Clear to transparent black: alpha 0 lets the underlay show; with passthrough off the
            // compositor shows black, so the night view is unchanged.
            var cam = GameObject.Find("CenterEyeAnchor")?.GetComponent<Camera>();
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            }

            manager.isInsightPassthroughEnabled = true;
            layer = manager.gameObject.GetComponent<OVRPassthroughLayer>();
            if (layer == null) layer = manager.gameObject.AddComponent<OVRPassthroughLayer>();
            Apply();
        }

        void Update()
        {
            // The wearer asked for no Quest boundary in this app, with any background: it is flown
            // seated. OVRManager sends the request; the system may still refuse (see BoundaryHidden).
            if (Supported && OVRManager.instance != null)
                OVRManager.instance.shouldBoundaryVisibilityBeSuppressed = true;

            // Checked once the runtime has had time to answer (it reports after initialisation).
            if (Supported && Time.frameCount == 120 && !OVRManager.IsInsightPassthroughSupported())
            {
                Supported = false;
                Debug.LogWarning("[NV] passthrough not supported on this device/runtime");
            }
        }

        /// <summary>0 = black … 1 = full passthrough.</summary>
        public void SetOpacity(float value)
        {
            opacity = Mathf.Clamp01(value);
            Apply();
        }

        void Apply()
        {
            if (layer == null) return;
            layer.textureOpacity = opacity;
            // Never hidden, not even at opacity 0 (which looks fully black): the system only agrees
            // to hide the boundary while a passthrough layer is running.
            layer.hidden = false;
        }
    }
}
