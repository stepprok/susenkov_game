using System.Collections;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using Debug = UnityEngine.Debug;

/// <summary>
/// Developer menu (F10). Jen když DevAccess.IsDeveloper.
/// F11 = foto režim (let kamera, skryté UI).
/// F12 = screenshot.
/// R ve foto režimu = start/stop nahrávání videa (snímky + volitelně ffmpeg → mp4).
/// </summary>
public class DevMenu : MonoBehaviour
{
    bool open;
    Rect win = new Rect(40, 40, 380, 680);
    string customMoney = "1000000";
    string customLevels = "1";
    string info = "";
    CursorLockMode prevLock;
    bool prevVisible;

    // --- foto režim ---
    bool photoMode;
    Transform photoCam;
    float flySpeed = 12f;
    float lookSens = 2.2f;
    float yaw, pitch;
    CharacterController playerCc;
    MonoBehaviour playerFpc;
    bool[] canvasWasActive;
    Canvas[] allCanvases;
    string lastShotPath = "";

    // --- video ---
    bool recording;
    string recordFolder;
    int recordFrame;
    float recordFps = 30f;
    float nextFrameTime;
    float recordStartTime;
    Coroutine recordRoutine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (FindFirstObjectByType<DevMenu>() != null) return;
        var go = new GameObject("DevMenu");
        DontDestroyOnLoad(go);
        go.AddComponent<DevMenu>();
    }

    void Update()
    {
        if (Keyboard.current == null) return;

        // nikdo kromě developera
        if (!DevAccess.IsDeveloper)
        {
            if (open) Close();
            if (photoMode) ExitPhotoMode();
            return;
        }

        if (!photoMode && Keyboard.current.f10Key.wasPressedThisFrame)
        {
            if (open) Close(); else Open();
        }

        if (Keyboard.current.f11Key.wasPressedThisFrame)
        {
            if (photoMode) ExitPhotoMode();
            else EnterPhotoMode();
        }

        if (Keyboard.current.f12Key.wasPressedThisFrame)
            TakeScreenshot();

        // R = start/stop video (jen ve foto režimu)
        if (photoMode && Keyboard.current.rKey.wasPressedThisFrame)
        {
            if (recording) StopRecording();
            else StartRecording();
        }

        if (photoMode) UpdatePhotoFly();
    }

    void Open()
    {
        open = true;
        prevLock = Cursor.lockState;
        prevVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void Close()
    {
        if (!open) return;
        open = false;
        Cursor.lockState = prevLock == CursorLockMode.None ? CursorLockMode.Locked : prevLock;
        Cursor.visible = prevLock == CursorLockMode.None ? false : prevVisible;
    }

    void OnGUI()
    {
        if (!DevAccess.IsDeveloper) return;

        if (photoMode)
        {
            var style = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.LowerCenter,
                fontSize = 16,
                normal = { textColor = new Color(1f, 1f, 1f, 0.8f) }
            };

            string rec = recording
                ? $"  ● REC {recordFrame} fr  {Time.unscaledTime - recordStartTime:0.0}s"
                : "";

            GUI.Label(new Rect(0, Screen.height - 36, Screen.width, 28),
                "FOTO  |  WASD  |  myš  |  Shift rychle  |  F12 foto  |  R video  |  F11/Esc konec" + rec,
                style);

            if (!string.IsNullOrEmpty(lastShotPath))
                GUI.Label(new Rect(0, Screen.height - 58, Screen.width, 22), lastShotPath, style);

            if (recording)
            {
                var old = GUI.color;
                GUI.color = new Color(1f, 0.15f, 0.1f, 0.9f);
                GUI.DrawTexture(new Rect(18, 18, 18, 18), Texture2D.whiteTexture);
                GUI.color = old;
            }
            return;
        }

        if (!open) return;
        win = GUILayout.Window(918273, win, Draw, "DEV MENU  (F10)");
    }

    void Draw(int id)
    {
        var inv = InventoryManager.Instance;
        var lm = LevelManager.Instance;

        GUILayout.Label($"Penize: {(inv != null ? MoneyFormat.Short(inv.money) : "-")} $   Level: {(lm != null ? lm.currentLevel : 0)}");

        GUILayout.Label("Penize");
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("+1 tis.")) Money(1000f);
        if (GUILayout.Button("+1 mil.")) Money(1000000f);
        if (GUILayout.Button("+1 mld.")) Money(1000000000f);
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        customMoney = GUILayout.TextField(customMoney, GUILayout.Width(150));
        if (GUILayout.Button("Pridat")) { if (float.TryParse(customMoney, out float m)) Money(m); }
        if (GUILayout.Button("Vynulovat")) { if (inv != null) { inv.money = 0f; inv.UpdateUI(); } }
        GUILayout.EndHorizontal();

        GUILayout.Space(6);
        GUILayout.Label("Level");
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("+1")) Levels(1);
        if (GUILayout.Button("+5")) Levels(5);
        if (GUILayout.Button("+10")) Levels(10);
        customLevels = GUILayout.TextField(customLevels, GUILayout.Width(60));
        if (GUILayout.Button("Pridat")) { if (int.TryParse(customLevels, out int n)) Levels(n); }
        GUILayout.EndHorizontal();
        if (GUILayout.Button("Level 8 (zona 2)")) SetLevel(8);
        if (GUILayout.Button("Level 15 (zona 3)")) SetLevel(15);
        if (GUILayout.Button("Level 1")) SetLevel(1);

        GUILayout.Space(6);
        GUILayout.Label("Tovarna  (" + CookieProgress.Format(CookieProgress.Total) + " / " + CookieProgress.Format(CookieProgress.Goal) + ")");
        if (GUILayout.Button("Odemknout tovarnu")) UnlockFactory();
        if (GUILayout.Button("+1000 susenek")) { CookieProgress.Add(1000); info = "+1000 susenek"; }

        GUILayout.Space(6);
        GUILayout.Label("Batoh / vybaveni");
        if (GUILayout.Button("+20 slotu batohu")) { if (inv != null) { inv.capacity += 20; inv.UpdateUI(); } }
        if (GUILayout.Button("Naplnit batoh susenkami")) FillCookies();
        if (GUILayout.Button("Odemknout vysavac + svitilnu")) Unlock();

        GUILayout.Space(8);
        GUILayout.Label("Foto / video (jen developer)");
        if (GUILayout.Button("FOTO REZIM (F11)"))
        {
            Close();
            EnterPhotoMode();
        }
        GUILayout.Label("F12 = foto   |   R ve foto = video start/stop");
        GUILayout.Label("Video: snimky do slozky, pokud je ffmpeg → mp4");

        GUILayout.Space(6);
        GUILayout.Label(info);
        if (!string.IsNullOrEmpty(lastShotPath))
            GUILayout.Label(lastShotPath);
        GUI.DragWindow();
    }

    // ============================================================ FOTO REZIM

    void EnterPhotoMode()
    {
        if (!DevAccess.IsDeveloper) return;
        if (photoMode) return;
        photoMode = true;
        open = false;
        lastShotPath = "";

        allCanvases = FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        canvasWasActive = new bool[allCanvases.Length];
        for (int i = 0; i < allCanvases.Length; i++)
        {
            canvasWasActive[i] = allCanvases[i].enabled;
            allCanvases[i].enabled = false;
        }

        var playerGo = GameObject.FindGameObjectWithTag("Player");
        if (playerGo != null)
        {
            playerCc = playerGo.GetComponent<CharacterController>();
            if (playerCc != null) playerCc.enabled = false;

            playerFpc = playerGo.GetComponent("FirstPersonController") as MonoBehaviour;
            if (playerFpc == null)
            {
                foreach (var mb in playerGo.GetComponents<MonoBehaviour>())
                {
                    if (mb != null && mb.GetType().Name.Contains("FirstPerson"))
                    { playerFpc = mb; break; }
                }
            }
            if (playerFpc != null) playerFpc.enabled = false;
        }

        var main = Camera.main;
        if (main != null)
        {
            photoCam = main.transform;
            yaw = photoCam.eulerAngles.y;
            pitch = photoCam.eulerAngles.x;
            if (pitch > 180f) pitch -= 360f;
        }

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        info = "Foto rezim ON";
    }

    void ExitPhotoMode()
    {
        if (!photoMode) return;
        if (recording) StopRecording();

        photoMode = false;

        if (allCanvases != null && canvasWasActive != null)
        {
            for (int i = 0; i < allCanvases.Length; i++)
                if (allCanvases[i] != null)
                    allCanvases[i].enabled = canvasWasActive[i];
        }
        allCanvases = null;
        canvasWasActive = null;

        if (playerFpc != null) playerFpc.enabled = true;
        if (playerCc != null) playerCc.enabled = true;
        playerFpc = null;
        playerCc = null;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        info = "Foto rezim OFF";
    }

    void UpdatePhotoFly()
    {
        var kb = Keyboard.current;
        var mouse = Mouse.current;
        if (kb == null || photoCam == null) return;

        if (kb.escapeKey.wasPressedThisFrame)
        {
            ExitPhotoMode();
            return;
        }

        if (mouse != null)
        {
            Vector2 delta = mouse.delta.ReadValue();
            yaw += delta.x * lookSens * 0.05f;
            pitch -= delta.y * lookSens * 0.05f;
            pitch = Mathf.Clamp(pitch, -89f, 89f);
            photoCam.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        float speed = flySpeed;
        if (kb.leftShiftKey.isPressed) speed *= 3f;
        if (kb.leftCtrlKey.isPressed) speed *= 0.3f;

        Vector3 move = Vector3.zero;
        if (kb.wKey.isPressed) move += photoCam.forward;
        if (kb.sKey.isPressed) move -= photoCam.forward;
        if (kb.aKey.isPressed) move -= photoCam.right;
        if (kb.dKey.isPressed) move += photoCam.right;
        if (kb.eKey.isPressed || kb.spaceKey.isPressed) move += Vector3.up;
        if (kb.qKey.isPressed) move += Vector3.down;

        if (move.sqrMagnitude > 0.0001f)
            photoCam.position += move.normalized * speed * Time.unscaledDeltaTime;
    }

    // ============================================================ SCREENSHOT

    void TakeScreenshot()
    {
        if (!DevAccess.IsDeveloper) return;
        try
        {
            string folder = Path.Combine(Application.dataPath, "..", "Screenshots");
            Directory.CreateDirectory(folder);
            string name = "shot_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png";
            string path = Path.GetFullPath(Path.Combine(folder, name));
            ScreenCapture.CaptureScreenshot(path);
            lastShotPath = path;
            info = "Screenshot: " + name;
            Debug.Log("[Dev] Screenshot: " + path);
        }
        catch (System.Exception e)
        {
            info = "Screenshot selhal: " + e.Message;
        }
    }

    // ============================================================ VIDEO

    void StartRecording()
    {
        if (!DevAccess.IsDeveloper || recording) return;

        string root = Path.Combine(Application.dataPath, "..", "Screenshots");
        Directory.CreateDirectory(root);
        recordFolder = Path.GetFullPath(Path.Combine(root, "vid_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss")));
        Directory.CreateDirectory(recordFolder);

        recording = true;
        recordFrame = 0;
        recordStartTime = Time.unscaledTime;
        nextFrameTime = Time.unscaledTime;
        recordRoutine = StartCoroutine(RecordLoop());
        info = "REC start → " + recordFolder;
        Debug.Log("[Dev] Video REC start: " + recordFolder);
    }

    void StopRecording()
    {
        if (!recording) return;
        recording = false;
        if (recordRoutine != null)
        {
            StopCoroutine(recordRoutine);
            recordRoutine = null;
        }

        int frames = recordFrame;
        float dur = Time.unscaledTime - recordStartTime;
        info = $"REC stop: {frames} snimku, {dur:0.0}s → {recordFolder}";
        Debug.Log("[Dev] " + info);

        TryFfmpeg(recordFolder, frames);
        lastShotPath = recordFolder;
    }

    IEnumerator RecordLoop()
    {
        var wait = new WaitForEndOfFrame();
        float interval = 1f / Mathf.Max(1f, recordFps);

        while (recording)
        {
            yield return wait;

            if (Time.unscaledTime < nextFrameTime) continue;
            nextFrameTime = Time.unscaledTime + interval;

            try
            {
                int w = Screen.width;
                int h = Screen.height;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                byte[] png = tex.EncodeToPNG();
                Object.Destroy(tex);

                string file = Path.Combine(recordFolder, $"frame_{recordFrame:D5}.png");
                File.WriteAllBytes(file, png);
                recordFrame++;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Dev] Frame capture: " + e.Message);
            }
        }
    }

    void TryFfmpeg(string folder, int frames)
    {
        if (frames < 2) return;
        try
        {
            string outMp4 = Path.Combine(folder, "video.mp4");
            string args = $"-y -framerate {recordFps:0.##} -i \"{Path.Combine(folder, "frame_%05d.png")}\" -c:v libx264 -pix_fmt yuv420p \"{outMp4}\"";

            var psi = new ProcessStartInfo
            {
                FileName = "ffmpeg",
                Arguments = args,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true
            };

            using (var p = Process.Start(psi))
            {
                if (p == null)
                {
                    info += "  |  ffmpeg neni v PATH (zustaly PNG snimky)";
                    return;
                }
                p.WaitForExit(120000);
                if (p.ExitCode == 0 && File.Exists(outMp4))
                {
                    info = "Video MP4: " + outMp4;
                    lastShotPath = outMp4;
                    Debug.Log("[Dev] ffmpeg OK: " + outMp4);
                }
                else
                {
                    info += "  |  ffmpeg selhal (PNG snimky zustaly)";
                    Debug.LogWarning("[Dev] ffmpeg exit " + p.ExitCode);
                }
            }
        }
        catch (System.Exception e)
        {
            info += "  |  ffmpeg neni dostupny: " + e.Message;
            Debug.Log("[Dev] ffmpeg: " + e.Message);
        }
    }

    // ============================================================ CHEATY

    void Money(float amount)
    {
        var inv = InventoryManager.Instance;
        if (inv == null) return;
        inv.AddMoney(amount);
        info = "+" + MoneyFormat.Short(amount) + " $";
    }

    void Levels(int add)
    {
        var lm = LevelManager.Instance;
        if (lm == null) return;
        lm.SetProgress(lm.TotalUpgradesBought + add);
        info = "Level " + lm.currentLevel;
    }

    void SetLevel(int level)
    {
        var lm = LevelManager.Instance;
        if (lm == null) return;
        lm.SetProgress(Mathf.Max(0, (level - 1) * Mathf.Max(1, lm.upgradesPerLevel)));
        info = "Level " + lm.currentLevel;
    }

    void UnlockFactory()
    {
        var lm = LevelManager.Instance;
        var tp = FindFirstObjectByType<Teleporter>();
        int needLevel = tp != null ? tp.requiredLevel : 20;
        if (lm != null && lm.currentLevel < needLevel) SetLevel(needLevel);
        CookieProgress.Set(Mathf.Max(CookieProgress.Total, CookieProgress.Goal));
        info = "Tovarna odemcena";
    }

    void FillCookies()
    {
        var inv = InventoryManager.Instance;
        if (inv == null) return;
        int n = 0;
        while (inv.AddItem("Cookies")) { if (++n > 100000) break; }
        info = "+" + n + " susenek";
    }

    void Unlock()
    {
        var um = UpgradeManager.Instance;
        if (um == null) return;
        int[] lv = um.GetLevelsCopy();
        lv[(int)UpgradeId.Vacuum] = Mathf.Max(1, lv[(int)UpgradeId.Vacuum]);
        lv[(int)UpgradeId.Flashlight] = Mathf.Max(1, lv[(int)UpgradeId.Flashlight]);
        um.SetLevels(lv, 0);
        if (FlashlightController.Instance != null) FlashlightController.Instance.AddBattery();
        info = "Odemceno";
    }
}