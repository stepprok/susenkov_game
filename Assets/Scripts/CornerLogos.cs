using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Logo školy vlevo nahoře a "Made with Unity" vpravo nahoře po spuštění hry, pak zmizí.
/// Obrázky: Assets/Resources/Logos/skola.png a Assets/Resources/Logos/unity.png
/// </summary>
public class CornerLogos : MonoBehaviour
{
    private const float LogoHeight = 130f;  // výška loga školy
    private const float UnityHeight = 70f;  // výška loga Unity
    private const float Margin = 30f;
    private const float ShowTime = 4f;      // jak dlouho loga po spuštění zůstanou
    private const float FadeTime = 0.8f;    // jak dlouho mizí

    private static readonly bool ShowInEditor = false; // true = ukazovat i při testování v editoru

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoStart()
    {
        // jen ve spuštěné (sestavené) hře a jen když začíná hlavním menu (první scéna)
        if (Application.isEditor && !ShowInEditor) return;
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex != 0) return;

        new GameObject("CornerLogos").AddComponent<CornerLogos>();
    }

    private void Awake()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900; // pod načítací obrazovkou

        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        // vlevo nahoře: škola
        AddLogo("Logos/skola", new Vector2(0f, 1f), LogoHeight, "OAUH");
        // vpravo nahoře: Unity
        AddLogo("Logos/unity", new Vector2(1f, 1f), UnityHeight, "Made with Unity");
    }

    private IEnumerator Start()
    {
        var group = gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false; // neblokuje klikání v menu

        yield return new WaitForSecondsRealtime(ShowTime);

        for (float t = 0f; t < FadeTime; t += Time.unscaledDeltaTime)
        {
            group.alpha = 1f - t / FadeTime;
            yield return null;
        }
        Destroy(gameObject);
    }

    private void AddLogo(string path, Vector2 corner, float height, string fallback)
    {
        var rt = new GameObject(path, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(transform, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = corner;
        rt.anchoredPosition = new Vector2(
            corner.x > 0.5f ? -Margin : Margin,
            corner.y > 0.5f ? -Margin : Margin);

        var tex = Resources.Load<Texture2D>(path);
        if (tex != null)
        {
            rt.sizeDelta = new Vector2(height * tex.width / tex.height, height);
            var img = rt.gameObject.AddComponent<RawImage>();
            img.texture = tex;
            img.raycastTarget = false;
        }
        else
        {
            // když obrázek chybí, ukáže se jen text
            Debug.LogWarning("[CornerLogos] Chybí obrázek Resources/" + path);
            rt.sizeDelta = new Vector2(400f, height);
            var text = rt.gameObject.AddComponent<TextMeshProUGUI>();
            text.text = fallback;
            text.fontSize = 36;
            text.alignment = corner.x > 0.5f ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;
            text.raycastTarget = false;
        }
    }
}