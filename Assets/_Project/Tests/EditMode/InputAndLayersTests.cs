using System.Linq;
using NUnit.Framework;
using QBLASTER.Controls;
using QBLASTER.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace QBLASTER.Tests
{
    public sealed class InputAndLayersTests
    {
        private const string ActionsPath = "Assets/_Project/Settings/Input/QBlasterControls.inputactions";

        [Test]
        public void GameLayers_MatchMigrationTable()
        {
            Assert.AreEqual(8, GameLayers.Player);
            Assert.AreEqual(9, GameLayers.World);
            Assert.AreEqual(10, GameLayers.CameraBlocker);
            Assert.AreEqual(11, GameLayers.Pickup);
            Assert.AreEqual(1 << 8, GameLayers.PlayerMask);
            Assert.AreEqual(1 << 9, GameLayers.CameraBlockMask);
            Assert.AreEqual(1 << 9, GameLayers.BulletHitMask);
            Assert.AreEqual((1 << 8) | (1 << 9), GameLayers.WallGunHitMask);
            Assert.AreEqual(1 << 8, GameLayers.PickupDetectMask);
            Assert.AreEqual(1 << 9, GameLayers.PlayerCollisionMask);
        }

        [Test]
        public void TagManager_HasNamedLayers()
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            SerializedProperty layers = tagManager.FindProperty("layers");
            foreach ((int index, string name) in GameLayers.NamedLayers)
            {
                Assert.AreEqual(name, layers.GetArrayElementAtIndex(index).stringValue, "Layer " + index);
            }
        }

        [Test]
        public void InputActionsAsset_HasAllRequiredActionsAndBindings()
        {
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ActionsPath);
            Assert.IsNotNull(asset, "QBlasterControls.inputactions must exist");
            var input = new QBlasterInput(asset);

            Assert.AreEqual(QBlasterInput.PlayerMapName, input.PlayerMap.name);
            Assert.IsNotNull(input.UIMap, "UI map for InputSystemUIInputModule is required");
            Assert.AreEqual(5, input.PlayerMap.actions.Count);

            // Move: WASD + arrows composites.
            var movePaths = input.Move.bindings.Select(b => b.effectivePath).ToArray();
            foreach (string path in new[]
                     {
                         "<Keyboard>/w", "<Keyboard>/s", "<Keyboard>/a", "<Keyboard>/d",
                         "<Keyboard>/upArrow", "<Keyboard>/downArrow", "<Keyboard>/leftArrow", "<Keyboard>/rightArrow",
                     })
            {
                CollectionAssert.Contains(movePaths, path, "Move binding " + path);
            }

            // Look: mouse delta (gated by LMB in PlayerInput) + primary touch drag.
            var lookPaths = input.Look.bindings.Select(b => b.effectivePath).ToArray();
            CollectionAssert.Contains(lookPaths, "<Mouse>/delta");
            CollectionAssert.Contains(lookPaths, "<Touchscreen>/primaryTouch/delta");

            CollectionAssert.Contains(input.Jump.bindings.Select(b => b.effectivePath).ToArray(), "<Keyboard>/space");
            CollectionAssert.Contains(input.Cancel.bindings.Select(b => b.effectivePath).ToArray(), "<Keyboard>/escape");

            Assert.AreEqual(0, input.Fire.bindings.Count, "Fire must have no device binding in the asset; the editor adds F at runtime only.");

            // Types.
            Assert.AreEqual(InputActionType.Value, input.Move.type);
            Assert.AreEqual("Vector2", input.Move.expectedControlType);
            Assert.AreEqual(InputActionType.Value, input.Look.type);
            Assert.AreEqual(InputActionType.Button, input.Jump.type);
            Assert.AreEqual(InputActionType.Button, input.Fire.type);
            Assert.AreEqual(InputActionType.Button, input.Cancel.type);
        }
    }
}
