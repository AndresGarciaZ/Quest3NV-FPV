using UnityEngine;

namespace NV
{
    /// <summary>
    /// Keeps the quad at the 1:1 size for the current FOV and distance. The FOV is editable at
    /// runtime because the camera's 1080p mode may crop or scale the sensor (measure it, Task 4).
    /// Unity's built-in Quad mesh is 1 × 1 m, so localScale = size in metres.
    /// </summary>
    [ExecuteAlways]
    public class NvQuadSizer : MonoBehaviour
    {
        [Tooltip("Horizontal FOV of camera + lens in degrees (16 mm C-mount on IMX585: 38.52)")]
        public float hFovDeg = 38.52f;
        [Tooltip("Vertical FOV in degrees (16 mm C-mount on IMX585: 22.35)")]
        public float vFovDeg = 22.35f;
        [Tooltip("Distance from the eye in metres. Any distance looks the same size; 2 m is comfortable to focus.")]
        public float distanceM = 2.0f;

        void LateUpdate() => Apply();
        void OnValidate() => Apply();

        public void Apply()
        {
            Vector2 s = FovQuad.Size(hFovDeg, vFovDeg, distanceM);
            transform.localPosition = new Vector3(0f, 0f, distanceM);
            transform.localRotation = Quaternion.identity;
            transform.localScale = new Vector3(s.x, s.y, 1f);
        }
    }
}
