using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace NV.EditorTools
{
    /// <summary>
    /// Keeps the build machine's network details out of the APK.
    ///
    /// Meta XR Core's Immersive Debugger DevAgent (<c>DevAgentBuildProcessor</c>, callback order 1)
    /// writes the Editor PC's LAN IP and an access token into
    /// <c>Assets/Resources/DevAgentSettings.asset</c> before every build, so they end up in the APK
    /// even when the DevAgent is disabled. This runs after it and clears both fields while the
    /// DevAgent is off. Fields are set through SerializedObject, so there is no compile-time
    /// dependency on the Meta SDK.
    /// </summary>
    internal sealed class NvStripDevAgent : IPreprocessBuildWithReport
    {
        const string AssetPath = "Assets/Resources/DevAgentSettings.asset";

        public int callbackOrder => 100;

        public void OnPreprocessBuild(BuildReport report)
        {
            var settings = AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetPath);
            if (settings == null) return;

            var so = new SerializedObject(settings);
            var enabled = so.FindProperty("enabled");
            if (enabled != null && enabled.boolValue) return;   // a developer turned it on deliberately

            bool changed = false;
            foreach (var name in new[] { "serverAddress", "accessToken" })
            {
                var p = so.FindProperty(name);
                if (p == null || p.propertyType != SerializedPropertyType.String || p.stringValue.Length == 0) continue;
                p.stringValue = "";
                changed = true;
            }
            if (!changed) return;

            so.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log("[NV] Cleared DevAgent server address and access token (DevAgent is disabled).");
        }
    }
}
