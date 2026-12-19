using UnityEngine;
using UnityEngine.SceneManagement;

namespace QBLASTER.Core
{
    /// <summary>
    /// Lives in Assets/_Project/Scenes/Boot.unity. Ensures the persistent services exist and
    /// loads the first gameplay scene. Until Module 8 builds the real Main Menu, the boot target
    /// points at the development probe scene; switch it to "MainMenu" when that scene exists.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class Bootstrapper : MonoBehaviour
    {
        [Header("Boot")]
        [Tooltip("Scene loaded after the services are ready. Module 8 switches this to MainMenu.")]
        [SerializeField] private string targetScene = "FoundationProbe";

        [SerializeField] private bool loadOnStart = true;

        public string TargetScene
        {
            get => targetScene;
            set => targetScene = value;
        }

        private void Awake()
        {
            GameServices.EnsureInitialized();
        }

        private void Start()
        {
            if (!loadOnStart)
            {
                return;
            }

            if (string.IsNullOrEmpty(targetScene))
            {
                Debug.LogWarning("[Bootstrapper] No target scene configured.");
                return;
            }

            if (SceneManager.GetActiveScene().name == targetScene)
            {
                return;
            }

            GameServices.Scenes.LoadScene(targetScene);
        }
    }
}
