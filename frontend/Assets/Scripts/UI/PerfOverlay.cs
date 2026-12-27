using System.Collections;
using ResortIsland.Waves;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static ResortIsland.UI.GuestNeedsKit;

namespace ResortIsland.UI
{
    /// <summary>
    /// Development builds only (and the editor): a small line in the top left corner with the frame rate of the last
    /// second, the slowest frame, the hitches and the response to the last tap (the frame the tap was read in → the
    /// end of the next frame, when its effect is on screen). Every 10 s the numbers of that time go to the log with
    /// the wave and its state ("[Perf] …", adb logcat -s Unity), for SCRUM-153. A tap on the line hides it to "fps".
    /// Release builds never create it.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class PerfOverlay : MonoBehaviour
    {
        private const float LogEverySeconds = 10f;

        private readonly FrameStats second = new FrameStats(1.0);
        private readonly FrameStats logWindow = new FrameStats(LogEverySeconds);
        private Canvas canvas;
        private TextMeshProUGUI label;
        private bool compact;
        private float refreshTimer;
        private float logTimer;
        private double pressedAt = -1;
        private WaveController waves;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void CreateInstance()
        {
            if (!Debug.isDebugBuild || FindFirstObjectByType<PerfOverlay>() != null) return;
            var go = new GameObject("Perf Overlay");
            DontDestroyOnLoad(go);
            go.AddComponent<PerfOverlay>();
        }

        private void Start()
        {
            canvas = NewCanvas("Perf Overlay Canvas", 1000);
            DontDestroyOnLoad(canvas.gameObject);
            RectTransform safe = SafeArea(canvas.transform);
            RectTransform box = At("Perf", safe, 4f, 2f, 330f, 16f);
            Image background = box.gameObject.AddComponent<Image>();
            background.color = new Color(0f, 0f, 0f, 0.45f);
            background.raycastTarget = true;
            box.gameObject.AddComponent<Button>().onClick.AddListener(() => compact = !compact);
            label = Label(box, "Text", FontWeight.Bold, 10f, Color.white, 4f, 3f, 326f);
        }

        private void OnDestroy()
        {
            if (canvas != null) Destroy(canvas.gameObject);
        }

        private void Update()
        {
            second.AddFrame(Time.unscaledDeltaTime);
            logWindow.AddFrame(Time.unscaledDeltaTime);

            // the press is read in this frame (before the game reacts, order -1000); its effect is on screen at the
            // end of the next frame, after the frame that reacted to it was presented
            if (Input.GetMouseButtonDown(0) && pressedAt < 0)
            {
                pressedAt = Time.realtimeSinceStartupAsDouble;
                StartCoroutine(MeasureResponse());
            }

            refreshTimer -= Time.unscaledDeltaTime;
            if (refreshTimer <= 0f && label != null)
            {
                refreshTimer = 0.25f;
                label.text = compact ? $"{second.FramesPerSecond:0} fps" : second.Summary();
            }

            logTimer += Time.unscaledDeltaTime;
            if (logTimer >= LogEverySeconds)
            {
                logTimer = 0f;
                int target = Application.targetFrameRate > 0 ? Application.targetFrameRate : 30;
                string verdict = logWindow.Meets(target) ? "ok" : $"BELOW {target} fps or a tap over 400 ms";
                Debug.Log($"[Perf] {WaveLabel()} {logWindow.Summary()} → {verdict}");
                logWindow.Reset();
            }
        }

        private IEnumerator MeasureResponse()
        {
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            double response = Time.realtimeSinceStartupAsDouble - pressedAt;
            second.AddResponse(response);
            logWindow.AddResponse(response);
            pressedAt = -1;
        }

        private string WaveLabel()
        {
            if (waves == null) waves = FindFirstObjectByType<WaveController>();
            if (waves == null || waves.State == null) return "no wave:";
            return $"wave {waves.State.NextWave} {waves.State.Current}:";
        }
    }
}
