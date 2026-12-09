using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace HotLaps.UI
{
    /// <summary>F1 abre el circuito, F2 la validación (Fase 6) y Esc el menú inicial (Fase 9b). Se crea solo al arrancar.</summary>
    public sealed class SceneSwitcher : MonoBehaviour
    {
        public const string CircuitScene = "Circuit";
        public const string ValidationScene = "Validation";
        public const string MenuScene = "Menu";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            var go = new GameObject("SceneSwitcher");
            DontDestroyOnLoad(go);
            go.AddComponent<SceneSwitcher>();
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            if (kb.f1Key.wasPressedThisFrame) Load(CircuitScene);
            else if (kb.f2Key.wasPressedThisFrame) Load(ValidationScene);
            // Esc: en las escenas con pausa la maneja PauseMenu; en el menú no hace nada
            else if (kb.escapeKey.wasPressedThisFrame && FindFirstObjectByType<PauseMenu>() == null
                     && FindFirstObjectByType<MenuScreen>() == null) Load(MenuScene);
        }

        public static void Load(string scene)
        {
            if (SceneManager.GetActiveScene().name == scene || !Application.CanStreamedLevelBeLoaded(scene)) return;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            SceneManager.LoadScene(scene);
        }
    }
}
