using QBLASTER.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace QBLASTER.EditorTools
{
    /// <summary>Builds Assets/_Project/Prefabs/UI/ArsenalHud.prefab (Godot arsenal.gd UI).</summary>
    public static class Module9PrefabBuilder
    {
        public const string ArsenalHudPrefabPath = "Assets/_Project/Prefabs/UI/ArsenalHud.prefab";

        public static GameObject BuildArsenalHudPrefab()
        {
            ProjectConfigurator.EnsureFolder("Assets/_Project/Prefabs/UI");
            TMP_FontAsset russo = Module2PrefabBuilder.LoadFont("RussoOne");

            var root = new GameObject("ArsenalHud");
            RectTransform canvasRect = (RectTransform)MenuUiBuilder.CreateCanvas(root.transform, "ArsenalCanvas", 20, out _).transform;

            RectTransform safeArea = MenuUiBuilder.NewRect("SafeArea", canvasRect);
            MenuUiBuilder.Stretch(safeArea);
            safeArea.gameObject.AddComponent<SafeAreaFitter>();

            TMP_Text title = MenuUiBuilder.CreateLabel(safeArea, "Title", "АРСЕНАЛ", 30, MenuTheme.Gold, russo, TextAlignmentOptions.Center);
            MenuUiBuilder.Fraction(title.rectTransform, 0.38f, 0.022f, 0.62f, 0.078f);
            MenuUiBuilder.AddOutline(title, MenuTheme.Navy, 0.18f);
            MenuUiBuilder.AddShadow(title, new Vector2(3f, 4f), new Color(0.015f, 0.045f, 0.09f, 0.9f));

            TMP_Text subtitle = MenuUiBuilder.CreateLabel(safeArea, "Subtitle", "8 МИШЕНЕЙ  //  3 ПУШКИ", 12, MenuTheme.Cyan, russo, TextAlignmentOptions.Center);
            MenuUiBuilder.Fraction(subtitle.rectTransform, 0.33f, 0.082f, 0.67f, 0.113f);

            Button backButton = MenuUiBuilder.CreateButton(safeArea, "BackButton", "←  НАЗАД", MenuTheme.Cyan, false, 18, russo, TextAlignmentOptions.Center, out _, out _, out _);
            MenuUiBuilder.Fraction((RectTransform)backButton.transform, 0.845f, 0.035f, 0.965f, 0.1f);

            TMP_Text hint = MenuUiBuilder.CreateLabel(safeArea, "Hint", "ESC — В МЕНЮ", 11, new Color(0.46f, 0.62f, 0.71f, 0.9f), russo, TextAlignmentOptions.MidlineRight);
            MenuUiBuilder.Fraction(hint.rectTransform, 0.84f, 0.108f, 0.965f, 0.136f);

            GameObject prefab = Module2PrefabBuilder.SavePrefab(root, ArsenalHudPrefabPath);
            if (prefab != null)
            {
                Debug.Log("[QBLASTER] Module 9 arsenal HUD prefab built: " + ArsenalHudPrefabPath);
            }

            return prefab;
        }
    }
}
