using UnityEngine;

namespace QBLASTER.Effects
{
    /// <summary>
    /// Keeps a world-space label facing the active camera (Godot billboard mode).
    /// Matching the camera's rotation keeps TMP's local +X aligned with screen right, so the text is
    /// upright and unmirrored (a 180-degree yaw would turn the back side toward the viewer and
    /// mirror every string). TMP's distance-field shader is double-sided.
    /// </summary>
    public sealed class Billboard : MonoBehaviour
    {
        public static readonly Quaternion FacingCameraCorrection = Quaternion.identity;

        private void LateUpdate()
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                transform.rotation = cam.transform.rotation * FacingCameraCorrection;
            }
        }

        /// <summary>Same orientation as LateUpdate, for editor-time previews/tests.</summary>
        public static Quaternion RotationFor(Camera cam)
        {
            return cam != null ? cam.transform.rotation * FacingCameraCorrection : Quaternion.identity;
        }
    }
}
