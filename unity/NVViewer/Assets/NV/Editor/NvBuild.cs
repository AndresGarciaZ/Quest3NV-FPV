using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace NV.EditorTools
{
    /// <summary>
    /// Batch-mode entry points (no Editor UI needed):
    ///   Unity.exe -batchmode -quit -projectPath unity/NVViewer -executeMethod NV.EditorTools.NvBuild.SetupScene
    ///   Unity.exe -batchmode -quit -projectPath unity/NVViewer -executeMethod NV.EditorTools.NvBuild.BuildApk
    /// Objects are found by NAME so this script has no compile-time dependency on the Meta SDK.
    /// </summary>
    public static class NvBuild
    {
        public const string ScenePath = "Assets/NV/NVViewer.unity";
        /// <summary>APK name carries the version (NvVersion.Current), e.g. Builds/NVViewer-0.2.0.apk.</summary>
        public static string ApkPath => $"Builds/NVViewer-FPV-{NvVersion.Current}.apk";
        const string ShaderName = "NV/Mono";
        // Meta XR Core SDK's head-tracked camera rig: TrackingSpace/CenterEyeAnchor is the eye camera.
        const string RigPrefab = "Packages/com.meta.xr.sdk.core/Prefabs/OVRCameraRig.prefab";

        [MenuItem("NV/Setup Scene")]
        public static void SetupScene()
        {
            // Fresh scene every time: nothing in it but Meta's camera rig and our quad.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RigPrefab);
            if (rigPrefab == null) Fail("OVRCameraRig prefab not found at " + RigPrefab);
            PrefabUtility.InstantiatePrefab(rigPrefab, scene);

            var eye = GameObject.Find("CenterEyeAnchor");
            if (eye == null) Fail("CenterEyeAnchor not found under OVRCameraRig");

            // Clear to transparent black: outside the quad the Quest passthrough (NvPassthrough,
            // an underlay layer) shows through; with passthrough off it is black as before.
            var cam = eye.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);

            // Head-locked quad: a child of the eye anchor moves with the head, and needs no
            // positional tracking (which can be lost in the dark).
            // The pivot sits at the eye and is ROTATED by the mount-calibration offset
            // (add-nv-auto-gain D6): an angle, so it lines up at any distance and the quad
            // stays square-on to the line of sight. Quad and HUD hang under it.
            var pivot = new GameObject("NvPivot");
            pivot.transform.SetParent(eye.transform, worldPositionStays: false);

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "NvQuad";
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(pivot.transform, worldPositionStays: false);

            var shader = Shader.Find(ShaderName);
            if (shader == null) Fail("Shader " + ShaderName + " not found");
            var mat = new Material(shader) { name = "NvMono" };
            AssetDatabase.DeleteAsset("Assets/NV/NvMono.mat");
            AssetDatabase.CreateAsset(mat, "Assets/NV/NvMono.mat");
            var r = quad.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;

            quad.AddComponent<NvQuadSizer>().Apply();
            // Live camera feed (Task 4). No test pattern: until frames arrive the quad stays
            // black, which is what you want at night if the camera is missing.
            var bridge = quad.AddComponent<NvCameraBridge>();
            var feed = quad.AddComponent<NvFeedRenderer>();
            feed.bridge = bridge;
            var sizer = quad.GetComponent<NvQuadSizer>();

            // Controls + HUD (Task 5). The HUD is its own head-locked object under the quad.
            var controls = quad.AddComponent<NvControls>();
            controls.bridge = bridge;
            controls.sizer = sizer;
            controls.quadRenderer = r;
            controls.feed = feed;
            controls.pivot = pivot.transform;
            var hudGo = new GameObject("NvHud");
            hudGo.transform.SetParent(pivot.transform, worldPositionStays: false);
            var hud = hudGo.AddComponent<NvHud>();
            hud.bridge = bridge;
            hud.sizer = sizer;
            hud.controls = controls;
            controls.hud = hud;

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            ApplyPlayerSettings();
            AssetDatabase.SaveAssets();
            Debug.Log("[NV] Scene ready: " + ScenePath);
        }

        /// <summary>Global Constraints: ARM64, IL2CPP, min API 32, OpenGLES3 only.</summary>
        static void ApplyPlayerSettings()
        {
            var android = NamedBuildTarget.Android;
            PlayerSettings.SetApplicationIdentifier(android, "com.nv.viewer.fpv");
            // Version in the app name, so the Quest library shows which build is installed.
            PlayerSettings.productName = "NV Viewer FPV " + NvVersion.Current;
            PlayerSettings.bundleVersion = NvVersion.Current;
            PlayerSettings.Android.bundleVersionCode = NvVersion.Code(NvVersion.Current);
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel32;
            // GLES3 keeps the SurfaceTexture / external-texture fast path open for later.
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
            DisableVulkanOnlyXrOptions();
            EnablePassthroughSupport();
        }

        /// <summary>
        /// Meta project config "Passthrough Support" = Supported: adds the passthrough feature to the
        /// Android manifest (without it OVRManager refuses to start passthrough). Done by asset path
        /// and field name, so this editor script still has no compile-time Meta SDK dependency.
        /// </summary>
        static void EnablePassthroughSupport()
        {
            const string path = "Assets/Oculus/OculusProjectConfig.asset";
            var cfg = AssetDatabase.LoadMainAssetAtPath(path);
            if (cfg == null) Fail("Meta project config not found at " + path);
            var so = new SerializedObject(cfg);
            var support = so.FindProperty("_insightPassthroughSupport");   // 0 None, 1 Supported, 2 Required
            var enabled = so.FindProperty("insightPassthroughEnabled");
            if (support == null || enabled == null) Fail("Passthrough fields not found in " + path);
            if (support.intValue == 0) support.intValue = 1;
            enabled.boolValue = true;
            // Adds the BOUNDARY_VISIBILITY permission, so NvPassthrough may hide the boundary.
            var boundary = so.FindProperty("boundaryVisibilitySupport");
            if (boundary == null) Fail("boundaryVisibilitySupport not found in " + path);
            boundary.intValue = 1;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(cfg);
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Meta's setup enables OpenXR options that only work on Vulkan; with GLES3 they fail the
        /// build's OpenXR validation. Turn them off (Ruling 2026-12-06, Task 3). Done in code so a
        /// re-run of Meta's setup can't silently bring them back.
        /// </summary>
        static void DisableVulkanOnlyXrOptions()
        {
            var xr = UnityEngine.XR.OpenXR.OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            if (xr == null) Fail("OpenXR settings for Android not found");
            foreach (var f in xr.GetFeatures())
            {
                switch (f.GetType().Name)
                {
                    case "SpaceWarpFeature":         // Application SpaceWarp: Vulkan only
                    case "MetaXRSubsampledLayout":   // subsampled swapchain: Vulkan only
                        f.enabled = false;
                        EditorUtility.SetDirty(f);
                        break;
                    case "MetaQuestFeature":         // "Optimize Buffer Discards": Vulkan only
                        var so = new SerializedObject(f);
                        var p = so.FindProperty("m_optimizeBufferDiscards");
                        if (p != null) { p.boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); }
                        EditorUtility.SetDirty(f);
                        break;
                }
            }
        }

        [MenuItem("NV/Build APK")]
        public static void BuildApk()
        {
            EnablePassthroughSupport();   // also for builds made without re-running SetupScene
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = ApkPath,
                target = BuildTarget.Android,
                options = BuildOptions.None,
            });
            Debug.Log("[NV] Build " + report.summary.result + " size=" + report.summary.totalSize);
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                Fail("Build failed: " + report.summary.result);
        }

        static void Fail(string msg)
        {
            Debug.LogError("[NV] " + msg);
            if (Application.isBatchMode) EditorApplication.Exit(1);
            throw new System.InvalidOperationException(msg);
        }
    }
}
