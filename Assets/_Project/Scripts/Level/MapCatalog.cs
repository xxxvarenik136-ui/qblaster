namespace QBLASTER.Level
{
    public readonly struct PrototypeMapInfo
    {
        public readonly string SceneName;
        public readonly string Title;
        public readonly string Mode;
        public readonly string Description;
        public readonly float Radius;

        public PrototypeMapInfo(string sceneName, string title, string mode, string description, float radius)
        {
            SceneName = sceneName;
            Title = title;
            Mode = mode;
            Description = description;
            Radius = radius;
        }

        public string MenuLabel => $"{Title}  ·  {Mode}";
    }

    /// <summary>Catalog of the three prototype arenas shown by the main-menu map picker.</summary>
    public static class MapCatalog
    {
        public const string SmallSceneName = "Map_Small";
        public const string MediumSceneName = "Map_Medium";
        public const string BigSceneName = "Map_Big";

        public const string SmallScenePath = "Assets/_Project/Scenes/Map_Small.unity";
        public const string MediumScenePath = "Assets/_Project/Scenes/Map_Medium.unity";
        public const string BigScenePath = "Assets/_Project/Scenes/Map_Big.unity";

        public static readonly PrototypeMapInfo Small = new PrototypeMapInfo(
            SmallSceneName,
            "МАЛАЯ",
            "1v1 - 2v2 · SKIRMISH",
            "Компактная арена для быстрых дуэлей у центрального укрытия.",
            9.5f);

        public static readonly PrototypeMapInfo Medium = new PrototypeMapInfo(
            MediumSceneName,
            "СРЕДНЯЯ",
            "3v3 - 4v4 · TACTICAL",
            "Тактическая арена с центральной платформой, пандусами и боковыми укрытиями.",
            14.5f);

        public static readonly PrototypeMapInfo Big = new PrototypeMapInfo(
            BigSceneName,
            "БОЛЬШАЯ",
            "8v8 · BATTLEGROUND",
            "Большая арена с цитаделью в центре, кольцом укрытий и командными базами.",
            21f);

        public static readonly PrototypeMapInfo[] All = { Small, Medium, Big };

        public static PrototypeMapInfo Find(string sceneName)
        {
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].SceneName == sceneName)
                {
                    return All[i];
                }
            }

            return Small;
        }
    }
}
