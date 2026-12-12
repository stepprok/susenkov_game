using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

/// <summary>
/// Opravuje "mys v menu nefunguje": hra pouziva New Input System, ale EventSystem ve scene (nebo ten
/// vytvoreny jinym skriptem) mel starý StandaloneInputModule, ktery s ni nereaguje na klik.
/// Vytvori se sam pri startu a po kazdem nacteni sceny zkontroluje / opravi EventSystem.
/// </summary>
public class UIInputFix : MonoBehaviour
{
    static UIInputFix instance;
    float timer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (instance != null) return;
        var go = new GameObject("UIInputFix");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<UIInputFix>();
        SceneManager.sceneLoaded += (s, m) => Ensure();
        Ensure();
    }

    void Update()
    {
        // levna pojistka: nektery skript mohl EventSystem pozdeji znovu vytvorit se spatnym modulem
        timer += Time.unscaledDeltaTime;
        if (timer < 0.5f) return;
        timer = 0f;
        Ensure();
    }

    /// <summary>Zajisti, ze existuje EventSystem se spravnym input modulem.</summary>
    public static void Ensure()
    {
        var es = EventSystem.current != null ? EventSystem.current : Object.FindFirstObjectByType<EventSystem>();
        if (es == null)
        {
            var go = new GameObject("EventSystem");
            es = go.AddComponent<EventSystem>();
        }

#if ENABLE_INPUT_SYSTEM
        var old = es.GetComponent<StandaloneInputModule>();
        if (old != null) Object.Destroy(old);
        if (es.GetComponent<InputSystemUIInputModule>() == null)
            es.gameObject.AddComponent<InputSystemUIInputModule>();
#else
        if (es.GetComponent<StandaloneInputModule>() == null)
            es.gameObject.AddComponent<StandaloneInputModule>();
#endif
    }
}
