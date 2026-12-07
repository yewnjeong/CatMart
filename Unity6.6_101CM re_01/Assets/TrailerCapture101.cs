#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEngine;

public partial class TrailerCapture101 : MonoBehaviour
{
    const string Key = "101CM.TrailerCapture.Run";
    const string ScenePath = "Assets/101CM_Cat.unity";
    RecorderController recorder;
    CatPlayer cat;
    GameManager game;
    Camera cam;
    Rigidbody body;
    Renderer[] actorRenderers;
    Renderer[] setRenderers;
    static readonly float[] CameraOffsets = { 0, 32, -32, 65, -65, 110, -110 };
    Food rainbow;
    Vector3 start, gate, boxPosition, broomPosition, cartPosition;
    float clock, shotTime;
    int shot = -1;
    string destination;

    [InitializeOnLoadMethod]
    static void Register()
    {
        EditorApplication.playModeStateChanged -= OnMode;
        EditorApplication.playModeStateChanged += OnMode;
    }

    [MenuItem("101CM/Film Main Trailer %#F8")]
    static void Film() => BeginCapture(false);

    [MenuItem("101CM/Film Five Shorts %#F7")]
    static void FilmShorts() => BeginCapture(true);

    [MenuItem("101CM/Retake Day and Pinball %#F6")]
    static void FilmShortRetakes() => BeginCapture(true, true);

    static void BeginCapture(bool shorts, bool retakes = false)
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != ScenePath || scene.isDirty)
        {
            Debug.LogError("Trailer capture needs the saved 101CM_Cat scene in Edit Mode.");
            return;
        }
        SessionState.SetBool(Key, true);
        SessionState.SetBool(Key + ".Shorts", shorts);
        SessionState.SetBool(Key + ".Retakes", retakes);
        EditorApplication.isPlaying = true;
    }

    static void OnMode(PlayModeStateChange mode)
    {
        if (mode != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
        SessionState.EraseBool(Key);
        var capture = new GameObject("101CM Trailer Capture").AddComponent<TrailerCapture101>();
        capture.filmShorts = SessionState.GetBool(Key + ".Shorts", false);
        SessionState.EraseBool(Key + ".Shorts");
        capture.retakeShorts = SessionState.GetBool(Key + ".Retakes", false);
        SessionState.EraseBool(Key + ".Retakes");
    }

    IEnumerator Start()
    {
        yield return null;
        game = GameManager.I;
        cat = game.player;
        body = cat.GetComponent<Rigidbody>();
        cam = Camera.main;
        actorRenderers = cat.visual.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
        setRenderers = FindObjectsByType<Renderer>().Where(r => !r.transform.IsChildOf(cat.transform)
            && r.bounds.size.y > 0.12f && r.bounds.size.magnitude < 18f).ToArray();
        start = cat.transform.position;
        gate = game.exitGate.transform.position;
        boxPosition = FindAnyObjectByType<SnackBoxStack>().transform.position;
        broomPosition = FindAnyObjectByType<MagicBroom>().transform.position;
        cartPosition = FindAnyObjectByType<ShoppingCart>().transform.position;
        var follow = cam.GetComponent<CameraFollow>();
        if (follow) follow.enabled = false;
        if (GameFlowUI.I)
            foreach (var canvas in GameFlowUI.I.GetComponentsInChildren<Canvas>(true))
                canvas.enabled = false;

        if (filmShorts)
        {
            yield return CaptureShorts();
            EditorApplication.isPlaying = false;
            yield break;
        }

        var settings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
        recorder = new RecorderController(settings);
        var movie = ScriptableObject.CreateInstance<MovieRecorderSettings>();
        movie.name = "101CM Main Trailer";
        movie.EncoderSettings = new CoreEncoderSettings {
            Codec = CoreEncoderSettings.OutputCodec.MP4,
            EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High
        };
        movie.ImageInputSettings = new GameViewInputSettings { OutputWidth = 1920, OutputHeight = 1080 };
        var directory = Path.Combine(Application.dataPath, "..", "Recordings");
        Directory.CreateDirectory(directory);
        destination = Path.GetFullPath(Path.Combine(directory, "101CM-Main-Trailer-V3-" + DateTime.Now.ToString("yyyyMMdd-HHmmss")));
        movie.OutputFile = destination;
        settings.AddRecorderSettings(movie);
        settings.SetRecordModeToManual();
        settings.FrameRate = 30f;
        recorder.PrepareRecording();
        if (!recorder.StartRecording())
        {
            Debug.LogError("101CM trailer failed to start Recorder.");
            EditorApplication.isPlaying = false;
            yield break;
        }

        game.BeginGame();
        StartPulse();
        while (clock < 90f)
        {
            LateShot();
            if (pulse) pulse.volume = clock >= 21f && clock < 22f ? 0f
                : clock < 20f || clock >= 32f && clock < 62f ? 0.48f : 0.18f;
            yield return null;
            clock += Time.unscaledDeltaTime;
        }
        recorder.StopRecording();
        Debug.Log("101CM trailer saved: " + destination + ".mp4");
        EditorApplication.isPlaying = false;
    }

    void OnDisable()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        if (recorder != null && recorder.IsRecording()) recorder.StopRecording();
    }

    void Place(Vector3 pos, float height = 0.12f)
    {
        if (Physics.Raycast(pos + Vector3.up * 4f, Vector3.down, out var hit, 9f, ~(1 << 2), QueryTriggerInteraction.Ignore))
            pos.y = hit.point.y;
        body.position = pos + Vector3.up * height;
        cat.transform.position = body.position;
        body.linearVelocity = Vector3.zero;
        cat.InputEnabled = false;
        cat.AutoMove = null;
    }

    void Face(Vector3 target)
    {
        Vector3 dir = target - cat.transform.position;
        cat.visual.yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
    }

    void Orbit(Vector3 target, float distance, float pitch, float yaw, float fov = 42)
    {
        var rotation = Quaternion.Euler(pitch, yaw, 0);
        cam.transform.SetPositionAndRotation(target - rotation * Vector3.forward * distance, rotation);
        cam.fieldOfView = fov;
    }

    void LateUpdate()
    {
        if ((!filmShorts && clock >= 70f) || (filmShorts && episode == 4 && clock >= 15f) || actorRenderers == null || !cat || !cat.IsInvulnerable) return;
        foreach (var renderer in actorRenderers)
            if (renderer) renderer.enabled = true;
    }

    float ClearDistance(Vector3 target, Vector3 direction, float requested)
    {
        float clear = requested;
        var ray = new Ray(target, direction);
        foreach (var renderer in setRenderers)
        {
            if (!renderer || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
            var bounds = renderer.bounds;
            if (bounds.SqrDistance(target) >= clear * clear || bounds.Contains(target)) continue;
            bounds.Expand(0.14f);
            if (bounds.IntersectRay(ray, out float entry) && entry > 0.06f)
                clear = Mathf.Min(clear, entry - 0.14f);
        }
        return clear;
    }

    void Close(float distance, float angle = 0, float pitch = 10)
    {
        Vector3 target = cat.visual.BitePoint + Vector3.up * 0.15f;
        float yaw = cat.visual.yaw + 180f + angle;
        if (shot != framedShot || Mathf.Abs(angle - framedAngle) > 28f)
        {
            framedShot = shot;
            framedAngle = angle;
            correction = 0f;
            float best = 0f;
            foreach (float offset in CameraOffsets)
            {
                Vector3 direction = Quaternion.Euler(pitch, yaw + offset, 0f) * Vector3.back;
                float clear = ClearDistance(target, direction, distance);
                if (clear <= best) continue;
                best = clear;
                correction = offset;
                if (clear > distance * 0.92f) break;
            }
        }
        var towardCamera = Quaternion.Euler(pitch, yaw + correction, 0f) * Vector3.back;
        float usable = ClearDistance(target, towardCamera, distance);
        Orbit(target, Mathf.Clamp(usable, 0.8f, distance), pitch, yaw + correction);
    }

    int framedShot = -1;
    float framedAngle, correction;

    bool Cut(int index)
    {
        if (shot == index) return false;
        shot = index;
        shotTime = clock;
        return true;
    }

    AudioSource pulse;
    const float Beat = 60f / 144f;

    void StartPulse()
    {
        const int rate = 24000;
        var samples = new float[Mathf.RoundToInt(rate * Beat * 4f)];
        for (int i = 0; i < samples.Length; i++)
        {
            float time = (float)i / rate;
            int beat = Mathf.FloorToInt(time / Beat);
            float phase = time - beat * Beat;
            float kick = Mathf.Sin(2f * Mathf.PI * (54f * phase + 3f * (1f - Mathf.Exp(-35f * phase))))
                * Mathf.Exp(-20f * phase) * (beat % 2 == 0 ? 0.75f : 0.38f);
            float tick = Mathf.Sin(2f * Mathf.PI * 1840f * (phase % (Beat / 2f)))
                * Mathf.Exp(-105f * (phase % (Beat / 2f))) * 0.12f;
            samples[i] = kick + tick;
        }
        var clip = AudioClip.Create("Trailer pulse 144 BPM", samples.Length, 1, rate, false);
        clip.SetData(samples, 0);
        pulse = gameObject.AddComponent<AudioSource>();
        pulse.clip = clip;
        pulse.loop = true;
        pulse.Play();
        if (GameAudio.I) GameAudio.I.bgmVolume *= 0.35f;
    }

    void SafeMove(Vector3 target, float speed)
    {
        Vector3 delta = target - cat.transform.position;
        delta.y = 0;
        cat.AutoMove = delta.magnitude > 0.35f ? delta.normalized * speed : Vector3.zero;
    }

    void CartHit()
    {
        var cart = FindObjectsByType<ShoppingCart>()
            .OrderBy(c => (c.transform.position - cartPosition).sqrMagnitude).First();
        Vector3 cartPos = cart.transform.position;
        Vector3 dir = Vector3.ProjectOnPlane(Vector3.zero - cartPos, Vector3.up).normalized;
        if (dir == Vector3.zero) dir = Vector3.right;
        Place(cartPos + dir * 1.1f);
        Face(cartPos);
        cat.InputEnabled = true;
        cat.HitByCart(cartPos, dir, null);
    }

    void LateShot()
    {
        if (clock < 4f)
        {
            if (Cut(0))
            {
                for (int i = 0; i < 4; i++) cat.AddFollower();
                CartHit();
            }
            Close(clock < 1.25f ? 3.4f : clock < 2.5f ? 5.8f : 1.65f,
                clock < 1.25f ? 64f : clock < 2.5f ? -55f : 18f, clock < 2.5f ? 19f : 8f);
        }
        else if (clock < 8f)
        {
            if (clock < 6.4f && Cut(1))
            {
                Place(start, 2.2f);
                Face(Vector3.zero);
                body.linearVelocity = Vector3.ProjectOnPlane(-start, Vector3.up).normalized * 2.4f;
                GameAudio.Jump();
            }
            if (clock >= 6.4f && Cut(2)) cat.Emote(0);
            Close(clock < 6.4f ? 4.5f : 1.9f, clock < 6.4f ? 46f : -16f, 13f);
        }
        else if (clock < 11f)
        {
            Cut(3);
            Orbit(Vector3.zero, 37, 44, 162f + (clock - 8f) * 11f, 54);
        }
        else if (clock < 20f)
        {
            int part = Mathf.FloorToInt((clock - 11f) / 2.25f);
            if (Cut(4 + part))
            {
                Vector3 spot = part switch {
                    0 => start + Vector3.ProjectOnPlane(-start, Vector3.up).normalized * 2.5f,
                    1 => Vector3.Lerp(cartPosition, Vector3.zero, 0.3f),
                    2 => Vector3.Lerp(boxPosition, Vector3.zero, 0.55f),
                    _ => Vector3.Lerp(game.lastPieceSpawn.position, Vector3.zero, 0.35f)
                };
                Place(spot);
                Face(part == 3 ? game.lastPieceSpawn.position : Vector3.zero);
                if (part == 0) cat.Emote(0);
            }
            if (part < 3) SafeMove(Vector3.zero, 0.48f);
            Close(part == 0 ? 3.9f : 4.7f, (part % 2 == 0 ? 40f : -42f) + (clock - shotTime) * 15f, 22);
        }
        else if (clock < 32f)
        {
            if (clock < 22f && Cut(8))
            {
                Vector3 reveal = game.lastPieceSpawn.position;
                Vector3 towardCenter = Vector3.ProjectOnPlane(-reveal, Vector3.up).normalized;
                rainbow = Food.Create(FoodType.LastPiece, reveal, game.foodRoot, false);
                Place(reveal + towardCenter * 2f);
                Face(reveal);
            }
            AudioListener.pause = clock >= 21f && clock < 22f;
            if (clock >= 22f && Cut(9)) cat.Emote(1);
            int reaction = Mathf.FloorToInt((clock - 22f) / 1.45f);
            if ((clock < 22f || reaction % 3 == 0) && rainbow)
                Orbit(rainbow.FocusPoint, clock < 21f ? 3.6f : 2.1f, 13, 160);
            else if (reaction % 3 == 1)
                Close(1.5f, 12, 9);
            else
                Close(2.45f, 76, 24);
        }
        else if (clock < 62f)
        {
            AudioListener.pause = false;
            int beat = Mathf.Max(0, Mathf.FloorToInt((clock - 32f) / Beat));
            if (beat < 18)
            {
                if (Cut(20 + beat / 6))
                {
                    Place(new Vector3(3.5f, 0f, -4.5f));
                    Face(new Vector3(3.5f, 0f, -7f));
                    var type = beat < 6 ? FoodType.Cookie : beat < 12 ? FoodType.Croissant : FoodType.Candy;
                    var food = Food.Create(type, cat.visual.BitePoint + Vector3.back * 0.95f,
                        game.foodRoot, false);
                    food.Eat(cat);
                }
                Close(beat % 6 < 3 ? 2.2f : 1.85f, beat % 6 < 3 ? 20f : -34f, 13);
            }
            else if (beat < 35)
            {
                if (Cut(24)) CartHit();
                Close(beat % 4 < 2 ? 4.4f : 2.35f, beat % 4 < 2 ? 45f : -50f, 20);
            }
            else if (beat < 52)
            {
                if (Cut(25))
                {
                    Place(Vector3.Lerp(boxPosition, Vector3.zero, 0.24f));
                    Face(boxPosition);
                    var stack = FindObjectsByType<SnackBoxStack>()
                        .OrderBy(b => (b.transform.position - boxPosition).sqrMagnitude).First();
                    typeof(SnackBoxStack).GetMethod("Collapse", BindingFlags.Instance | BindingFlags.NonPublic)
                        ?.Invoke(stack, new object[] { cat.transform.position });
                }
                Close(beat % 4 < 2 ? 5.4f : 2.65f, beat % 4 < 2 ? 75f : -38f,
                    beat % 4 < 2 ? 40f : 25f);
            }
            else
            {
                if (Cut(26))
                {
                    var broom = FindAnyObjectByType<MagicBroom>();
                    Vector3 p = broom ? broom.transform.position : broomPosition;
                    Vector3 dir = Vector3.ProjectOnPlane(-p, Vector3.up).normalized;
                    if (dir == Vector3.zero) dir = Vector3.right;
                    Place(p + dir * 0.85f);
                    Face(p);
                    cat.InputEnabled = true;
                    cat.SweptByBroom(p, dir);
                }
                Close(beat % 6 < 3 ? 5.5f : 2.8f, beat % 6 < 3 ? 58f : -35f, 21);
            }
        }
        else if (clock < 65f)
        {
            if (Cut(27))
            {
                Place(Vector3.zero);
                Face(Vector3.back);
                Time.timeScale = 0.22f;
                var food = Food.Create(FoodType.Cookie, cat.visual.BitePoint + Vector3.back * 0.9f,
                    game.foodRoot, false);
                food.Eat(cat);
            }
            Close(1.44f, 13f - (clock - 62f) * 9f, 9);
        }
        else if (clock < 70f)
        {
            if (Cut(28))
            {
                Time.timeScale = 1f;
                Vector3 reveal = rainbow ? rainbow.transform.position : game.lastPieceSpawn.position;
                Place(Vector3.Lerp(reveal, Vector3.zero, 0.24f));
                Face(reveal);
                cat.Emote(0);
            }
            if (rainbow && clock < 68f)
                SafeMove(rainbow.transform.position, 0.37f);
            else cat.AutoMove = null;
            if (clock < 67f) Close(3.8f, 130, 18);
            else if (clock < 68.5f && rainbow) Orbit(rainbow.FocusPoint, 2.35f, 14, 150);
            else Close(2.2f, -20);
        }
        else if (clock < 78f)
        {
            if (Cut(29))
            {
                if (rainbow) Destroy(rainbow.gameObject);
                Vector3 inward = Vector3.ProjectOnPlane(-gate, Vector3.up).normalized;
                Place(gate + inward * 2.4f);
                Face(gate);
                if (cat.FollowerCount == 0)
                    for (int i = 0; i < 3; i++) cat.AddFollower();
                game.exitGate.Open();
                StartCoroutine(TransformCat());
            }
            Close(clock < 72f ? 3.25f : 3f, (clock - 70f) * 18f - 70f, 16);
        }
        else if (clock < 82f)
        {
            if (Cut(30)) cat.Emote(0);
            Close(clock < 80.2f ? 2.4f : 3.6f, clock < 80.2f ? 10f : -35f, 12);
        }
    }

    IEnumerator TransformCat()
    {
        yield return cat.MergeFollowers();
        GameAudio.ExitOpen();
        cat.BecomeRainbow();
        yield return new WaitForSeconds(1.4f);
        cat.Emote(0);
        cat.StartCelebration();
    }

    void OnGUI()
    {
        if (filmShorts)
        {
            DrawShortGraphics();
            return;
        }
        if (shot < 0 || clock < 82f) return;
        float alpha = Mathf.Clamp01((clock - 82f) / 0.7f);
        GUI.color = new Color(1f, 1f, 1f, alpha);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        if (clock < 83f) return;
        GUI.color = new Color(1, 1, 1, Mathf.Clamp01((clock - 83f) / 0.7f));
        var style = new GUIStyle(GUI.skin.label) {
            alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(Screen.height * 0.17f), fontStyle = FontStyle.Bold
        };
        style.normal.textColor = new Color(0.22f, 0.14f, 0.32f);
        GUI.Label(new Rect(0, 0, Screen.width, Screen.height), "101CM", style);
        GUI.color = Color.white;
    }
}
#endif
