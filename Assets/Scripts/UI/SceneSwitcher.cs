using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace HotLaps.UI
{
    /// <summary>En el build: F1 abre el circuito y F2 la escena de validación (Fase 6). Se crea solo al arrancar.</summary>
    public sealed class SceneSwitcher : MonoBehaviour
    {
        public const string CircuitScene = "Circuit";
        public const string ValidationScene = "Validation";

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
        }

        private static void Load(string scene)
        {
            if (SceneManager.GetActiveScene().name == scene || !Application.CanStreamedLevelBeLoaded(scene)) return;
            Time.timeScale = 1f;
            SceneManager.LoadScene(scene);
        }
    }
}
