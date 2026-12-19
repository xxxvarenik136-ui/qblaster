using UnityEngine;
using UnityEngine.UI;

namespace QBLASTER.UI
{
    /// <summary>
    /// Keeps the HUD content inside Screen.safeArea (Migration.md 7.1 / 13.14; improvement over Godot,
    /// which ignored notches). Re-applies the normalized anchors whenever the safe area or screen size changes.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class SafeAreaFitter : MonoBehaviour
    {
        private RectTransform _rectTransform;
        private Rect _lastSafeArea;
        private Vector2Int _lastScreenSize;

        private void Awake()
        {
            _rectTransform = (RectTransform)transform;
            Apply();
        }

        private void OnEnable()
        {
            Apply();
        }

        private void Update()
        {
            Rect safe = Screen.safeArea;
            Vector2Int size = new Vector2Int(Screen.width, Screen.height);
            if (safe != _lastSafeArea || size != _lastScreenSize)
            {
                Apply();
            }
        }

        public void Apply()
        {
            if (_rectTransform == null)
            {
                _rectTransform = (RectTransform)transform;
            }

            Rect safe = Screen.safeArea;
            Vector2 screenSize = new Vector2(Screen.width, Screen.height);
            _lastSafeArea = safe;
            _lastScreenSize = new Vector2Int(Screen.width, Screen.height);
            Vector2 anchorMin = ComputeAnchorMin(safe, screenSize);
            Vector2 anchorMax = ComputeAnchorMax(safe, screenSize);
            _rectTransform.anchorMin = anchorMin;
            _rectTransform.anchorMax = anchorMax;
            _rectTransform.offsetMin = Vector2.zero;
            _rectTransform.offsetMax = Vector2.zero;
        }

        public static Vector2 ComputeAnchorMin(Rect safeArea, Vector2 screenSize)
        {
            if (screenSize.x <= 0f || screenSize.y <= 0f)
            {
                return Vector2.zero;
            }

            return new Vector2(
                Mathf.Clamp01(safeArea.xMin / screenSize.x),
                Mathf.Clamp01(safeArea.yMin / screenSize.y));
        }

        public static Vector2 ComputeAnchorMax(Rect safeArea, Vector2 screenSize)
        {
            if (screenSize.x <= 0f || screenSize.y <= 0f)
            {
                return Vector2.one;
            }

            return new Vector2(
                Mathf.Clamp01(safeArea.xMax / screenSize.x),
                Mathf.Clamp01(safeArea.yMax / screenSize.y));
        }
    }

    /// <summary>World/UI canvas coordinate conversion shared by the raw-input HUD widgets.</summary>
    public static class UiInputMath
    {
        /// <summary>
        /// Converts a screen pixel position into the widget's top-left/y-down local coordinate space.
        /// </summary>
        public static bool TryScreenToTopLeft(RectTransform rectTransform, Vector2 screenPosition, out Vector2 topLeftPoint)
        {
            topLeftPoint = Vector2.zero;
            if (rectTransform == null)
            {
                return false;
            }

            Rect rect = rectTransform.rect;
            if (rect.width <= 0f || rect.height <= 0f)
            {
                return false;
            }

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenPosition, null, out Vector2 local))
            {
                return false;
            }

            topLeftPoint = new Vector2(local.x - rect.xMin, rect.yMax - local.y);
            return true;
        }

        public static bool IsInsideTopLeft(Rect topLeftRect, Vector2 topLeftPoint)
        {
            return topLeftRect.Contains(topLeftPoint);
        }

        public static bool IsOverActiveRect(RectTransform rectTransform, Vector2 screenPosition)
        {
            if (rectTransform == null || !rectTransform.gameObject.activeInHierarchy)
            {
                return false;
            }

            return RectTransformUtility.RectangleContainsScreenPoint(rectTransform, screenPosition, null);
        }

        public static bool IsOverAnyBlockers(RectTransform[] blockers, Vector2 screenPosition)
        {
            if (blockers == null)
            {
                return false;
            }

            for (int i = 0; i < blockers.Length; i++)
            {
                if (IsOverActiveRect(blockers[i], screenPosition))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Inverse of <see cref="TryScreenToTopLeft"/> (used by tests and layout previews).</summary>
        public static bool TryTopLeftToScreen(RectTransform rectTransform, Vector2 topLeftPoint, out Vector2 screenPosition)
        {
            screenPosition = Vector2.zero;
            if (rectTransform == null)
            {
                return false;
            }

            Rect rect = rectTransform.rect;
            if (rect.width <= 0f || rect.height <= 0f)
            {
                return false;
            }

            Vector2 local = new Vector2(rect.xMin + topLeftPoint.x, rect.yMax - topLeftPoint.y);
            Vector3 world = rectTransform.TransformPoint(new Vector3(local.x, local.y, 0f));
            screenPosition = RectTransformUtility.WorldToScreenPoint(null, world);
            return true;
        }
    }
}
