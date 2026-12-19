using System;
using UnityEngine.InputSystem;

namespace QBLASTER.Controls
{
    /// <summary>
    /// Typed access to QBlasterControls.inputactions (Player + UI maps).
    /// Actions in the Player map: Move, Look, Jump, Fire, Cancel.
    /// Fire has no device binding in the asset; the F key is added only in the editor (see FoundationProbe)
    /// so desktop builds keep the original touch-first control scheme.
    /// </summary>
    public sealed class QBlasterInput
    {
        public const string PlayerMapName = "Player";
        public const string UIMapName = "UI";

        public InputActionAsset Asset { get; }
        public InputActionMap PlayerMap { get; }
        public InputActionMap UIMap { get; }
        public InputAction Move { get; }
        public InputAction Look { get; }
        public InputAction Jump { get; }
        public InputAction Fire { get; }
        public InputAction Cancel { get; }

        public QBlasterInput(InputActionAsset asset)
        {
            Asset = asset != null ? asset : throw new ArgumentNullException(nameof(asset));
            PlayerMap = asset.FindActionMap(PlayerMapName, true);
            UIMap = asset.FindActionMap(UIMapName, false);
            Move = PlayerMap.FindAction("Move", true);
            Look = PlayerMap.FindAction("Look", true);
            Jump = PlayerMap.FindAction("Jump", true);
            Fire = PlayerMap.FindAction("Fire", true);
            Cancel = PlayerMap.FindAction("Cancel", true);
        }

        /// <summary>Returns the project-wide action asset configured in Project Settings > Input System.</summary>
        public static QBlasterInput FromProjectWideActions()
        {
            InputActionAsset asset = InputSystem.actions;
            if (asset == null)
            {
                throw new InvalidOperationException(
                    "Project-wide Input Actions are not assigned. Expected Assets/_Project/Settings/Input/QBlasterControls.inputactions.");
            }

            return new QBlasterInput(asset);
        }

        public static bool TryFromProjectWideActions(out QBlasterInput input)
        {
            InputActionAsset asset = InputSystem.actions;
            if (asset == null)
            {
                input = null;
                return false;
            }

            input = new QBlasterInput(asset);
            return true;
        }
    }
}
