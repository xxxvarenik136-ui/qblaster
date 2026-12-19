using System.Collections.Generic;
using System.IO;
using QBLASTER.Core;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace QBLASTER.EditorTools
{
    /// <summary>
    /// One-shot project configuration for Module 1 (Migration.md 1.1–1.6).
    /// Can be invoked from the QBLASTER menu or from batchmode with
    /// -executeMethod QBLASTER.EditorTools.ProjectConfigurator.ConfigureModule1.
    /// </summary>
    public static class ProjectConfigurator
    {
        private const string UrpFolder = "Assets/_Project/Settings/Rendering";
        private const string InputActionsPath = "Assets/_Project/Settings/Input/QBlasterControls.inputactions";

        [MenuItem("QBLASTER/Setup/1. Configure Project (Module 1)")]
        public static void ConfigureModule1()
        {
            EnsureFolder("Assets/_Project/Settings");
            EnsureFolder("Assets/_Project/Resources");
            MoveRenderingSettings();
            ConfigurePlayer();
            ConfigureLayers();
            ConfigurePhysics();
            ConfigureTime();
            ConfigureRendering();
            ConfigureInput();
            CleanTemplate();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[QBLASTER] Project configuration (Module 1) complete.");
        }

        // ------------------------------------------------------------ player / platforms

        private static void ConfigurePlayer()
        {
            PlayerSettings.companyName = "QBLASTER";
            PlayerSettings.productName = GameConstants.ProductName;
            PlayerSettings.bundleVersion = GameConstants.Version;
            PlayerSettings.colorSpace = ColorSpace.Linear;

            // 1280x720 reference, landscape only.
            PlayerSettings.defaultScreenWidth = GameConstants.ReferenceWidth;
            PlayerSettings.defaultScreenHeight = GameConstants.ReferenceHeight;
            PlayerSettings.defaultIsNativeResolution = false;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            // Identifiers.
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, GameConstants.AndroidPackage);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, GameConstants.AndroidPackage);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, GameConstants.AndroidPackage);
            PlayerSettings.Android.bundleVersionCode = 1;

            // Android: IL2CPP, ARM64 + ARMv7, Vulkan with GLES3 fallback.
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLES3 });

            // Windows: D3D12 preferred with D3D11 fallback. IL2CPP is used when the Windows IL2CPP
            // variation is installed; otherwise Mono stays (documented in Docs/MigrationLog.md).
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D12, GraphicsDeviceType.Direct3D11 });
            if (IsWindowsIl2CppInstalled())
            {
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.IL2CPP);
            }

            // Input System only (new Input System package).
            var playerSettingsObject = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            SerializedProperty inputHandler = playerSettingsObject.FindProperty("activeInputHandler");
            if (inputHandler != null)
            {
                inputHandler.intValue = 1;
                playerSettingsObject.ApplyModifiedPropertiesWithoutUndo();
            }

            Debug.Log("[QBLASTER] Player settings configured: QBLASTER 2.0, landscape, com.qblaster.game, 1280x720, D3D12/D3D11, Android IL2CPP Vulkan/GLES3.");
        }

        private static bool IsWindowsIl2CppInstalled()
        {
            string root = Path.Combine(EditorApplication.applicationContentsPath, "PlaybackEngines", "windowsstandalonesupport", "Variations");
            if (!Directory.Exists(root))
            {
                return false;
            }

            foreach (string dir in Directory.GetDirectories(root))
            {
                if (Path.GetFileName(dir).ToLowerInvariant().Contains("il2cpp"))
                {
                    return true;
                }
            }

            return false;
        }

        // ------------------------------------------------------------ layers / physics / time

        private static void ConfigureLayers()
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            SerializedProperty layers = tagManager.FindProperty("layers");
            foreach ((int index, string name) in GameLayers.NamedLayers)
            {
                SerializedProperty element = layers.GetArrayElementAtIndex(index);
                element.stringValue = name;
            }

            tagManager.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigurePhysics()
        {
            foreach (int layer in new[] { GameLayers.Player, GameLayers.World, GameLayers.CameraBlocker, GameLayers.Pickup })
            {
                for (int other = 0; other < 32; other++)
                {
                    Physics.IgnoreLayerCollision(layer, other, false);
                }
            }

            // Player touches World and Pickup triggers only.
            for (int other = 0; other < 32; other++)
            {
                if (other != GameLayers.World && other != GameLayers.Pickup)
                {
                    Physics.IgnoreLayerCollision(GameLayers.Player, other, true);
                }
            }

            // Pickup triggers only detect the Player.
            for (int other = 0; other < 32; other++)
            {
                if (other != GameLayers.Player)
                {
                    Physics.IgnoreLayerCollision(GameLayers.Pickup, other, true);
                }
            }

            // CameraBlocker never takes part in physics contacts; camera queries use GameLayers.CameraBlockMask.
            for (int other = 0; other < 32; other++)
            {
                Physics.IgnoreLayerCollision(GameLayers.CameraBlocker, other, true);
            }

            var dynamics = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/DynamicsManager.asset")[0]);
            SerializedProperty queriesHitTriggers = dynamics.FindProperty("m_QueriesHitTriggers");
            if (queriesHitTriggers != null)
            {
                queriesHitTriggers.boolValue = false;
                dynamics.ApplyModifiedPropertiesWithoutUndo();
            }
            else
            {
                Debug.LogWarning("[QBLASTER] m_QueriesHitTriggers not found in DynamicsManager.asset");
            }
        }

        private static void ConfigureTime()
        {
            // 60 Hz physics tick (Godot default). Unity 6.6 stores the fixed timestep as a rational
            // (m_Count / rate); older versions expose it as a plain float property.
            Time.fixedDeltaTime = GameConstants.FixedTimestep;
            var timeManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TimeManager.asset")[0]);
            SerializedProperty fixedTimestep = timeManager.FindProperty("Fixed Timestep");
            if (fixedTimestep != null && fixedTimestep.propertyType == SerializedPropertyType.Float)
            {
                fixedTimestep.floatValue = GameConstants.FixedTimestep;
                timeManager.ApplyModifiedPropertiesWithoutUndo();
                return;
            }

            SerializedProperty count = timeManager.FindProperty("Fixed Timestep.m_Count");
            SerializedProperty numerator = timeManager.FindProperty("Fixed Timestep.m_Rate.m_Numerator");
            SerializedProperty denominator = timeManager.FindProperty("Fixed Timestep.m_Rate.m_Denominator");
            if (count != null && numerator != null && denominator != null && denominator.intValue != 0)
            {
                double rate = (double)numerator.intValue / denominator.intValue;
                count.intValue = Mathf.RoundToInt((float)(GameConstants.FixedTimestep * rate));
                timeManager.ApplyModifiedPropertiesWithoutUndo();
                Time.fixedDeltaTime = GameConstants.FixedTimestep;
                EditorUtility.SetDirty(timeManager.targetObject);
                AssetDatabase.SaveAssets();
            }
        }

        // ------------------------------------------------------------ rendering

        private static void MoveRenderingSettings()
        {
            if (AssetDatabase.IsValidFolder("Assets/Settings") && !AssetDatabase.IsValidFolder(UrpFolder))
            {
                string error = AssetDatabase.MoveAsset("Assets/Settings", UrpFolder);
                if (!string.IsNullOrEmpty(error))
                {
                    Debug.LogError("[QBLASTER] Could not move Assets/Settings: " + error);
                }
            }
        }

        private static void ConfigureRendering()
        {
            ConfigureUrpAsset(
                UrpFolder + "/PC_RPAsset.asset",
                hdr: false,
                depthTexture: false,
                opaqueTexture: false,
                renderScale: 1f,
                msaa: 1,
                mainLightShadows: true,
                additionalLightShadows: true,
                shadowDistance: 60f,
                shadowCascades: 2,
                mainLightShadowResolution: 4096,
                softShadows: true,
                gpuResidentDrawer: false);

            ConfigureUrpAsset(
                UrpFolder + "/Mobile_RPAsset.asset",
                hdr: false,
                depthTexture: false,
                opaqueTexture: false,
                renderScale: 1f,
                msaa: 1,
                mainLightShadows: true,
                additionalLightShadows: false,
                shadowDistance: 30f,
                shadowCascades: 1,
                mainLightShadowResolution: 1024,
                softShadows: false,
                gpuResidentDrawer: false);
        }

        private static void ConfigureUrpAsset(
            string path,
            bool hdr,
            bool depthTexture,
            bool opaqueTexture,
            float renderScale,
            int msaa,
            bool mainLightShadows,
            bool additionalLightShadows,
            float shadowDistance,
            int shadowCascades,
            int mainLightShadowResolution,
            bool softShadows,
            bool gpuResidentDrawer)
        {
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if (asset == null)
            {
                Debug.LogWarning("[QBLASTER] URP asset not found: " + path);
                return;
            }

            var serialized = new SerializedObject(asset);
            SetBool(serialized, "m_SupportsHDR", hdr);
            SetBool(serialized, "m_RequireDepthTexture", depthTexture);
            SetBool(serialized, "m_RequireOpaqueTexture", opaqueTexture);
            SetFloat(serialized, "m_RenderScale", renderScale);
            SetInt(serialized, "m_MSAA", msaa);
            SetBool(serialized, "m_MainLightShadowsSupported", mainLightShadows);
            SetBool(serialized, "m_AdditionalLightShadowsSupported", additionalLightShadows);
            SetFloat(serialized, "m_ShadowDistance", shadowDistance);
            SetInt(serialized, "m_ShadowCascadeCount", shadowCascades);
            SetInt(serialized, "m_MainLightShadowmapResolution", mainLightShadowResolution);
            SetBool(serialized, "m_SoftShadowsSupported", softShadows);
            SetBool(serialized, "m_GPUResidentDrawerMode", gpuResidentDrawer);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
        }

        private static void SetBool(SerializedObject serialized, string name, bool value)
        {
            SerializedProperty property = serialized.FindProperty(name);
            if (property != null)
            {
                property.boolValue = value;
            }
        }

        private static void SetInt(SerializedObject serialized, string name, int value)
        {
            SerializedProperty property = serialized.FindProperty(name);
            if (property != null)
            {
                property.intValue = value;
            }
            else
            {
                Debug.LogWarning("[QBLASTER] Serialized property not found: " + name);
            }
        }

        private static void SetFloat(SerializedObject serialized, string name, float value)
        {
            SerializedProperty property = serialized.FindProperty(name);
            if (property != null)
            {
                property.floatValue = value;
            }
            else
            {
                Debug.LogWarning("[QBLASTER] Serialized property not found: " + name);
            }
        }

        // ------------------------------------------------------------ input / cleanup

        private static void ConfigureInput()
        {
            var actions = AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>(InputActionsPath);
            if (actions == null)
            {
                Debug.LogError("[QBLASTER] Input actions asset not found: " + InputActionsPath);
                return;
            }

            EditorBuildSettings.AddConfigObject("com.unity.input.settings.actions", actions, true);
        }

        private static void CleanTemplate()
        {
            DeleteAssetIfExists("Assets/TutorialInfo");
            DeleteAssetIfExists("Assets/Readme.asset");
            DeleteAssetIfExists("Assets/InputSystem_Actions.inputactions");
        }

        private static void DeleteAssetIfExists(string path)
        {
            if (AssetDatabase.LoadAssetAtPath<Object>(path) != null || File.Exists(path) || Directory.Exists(path))
            {
                AssetDatabase.DeleteAsset(path);
            }
        }

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            string leaf = Path.GetFileName(path);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
