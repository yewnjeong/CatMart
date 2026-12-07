#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEngine;

public partial class TrailerCapture101
{
    static readonly string[] ShortNames = { "Cats-Day", "Watch-the-Broom", "Cat-Mukbang", "Cart-Pinball", "Find-the-Color" };
    static readonly int[] ShortSeconds = { 25, 15, 20, 15, 30 };
    static readonly FoodType[] Snacks = { FoodType.Cookie, FoodType.Croissant, FoodType.Candy, FoodType.Pudding };
    readonly Vector3 foodMark = new Vector3(3.5f, 0f, -4.5f);
    bool filmShorts, retakeShorts, showShortEnd;
    int episode;
    Vector3 bench, shop, broomMark, broomDirection, exitPoint;
    MagicBroom broom;
    ShoppingCart heroCart;
    Food storyCat;
    float musicLevel;

    IEnumerator CaptureShorts()
    {
        game.BeginGame();
        while (StartSequence.Running) yield return null;
        cat.InputEnabled = false;
        var benchRenderer = setRenderers.FirstOrDefault(r => r && (r.name.IndexOf("bench", StringComparison.OrdinalIgnoreCase) >= 0
            || r.sharedMaterials.Any(m => m && m.name.IndexOf("bench", StringComparison.OrdinalIgnoreCase) >= 0)));
        bench = benchRenderer ? benchRenderer.bounds.center : new Vector3(-9f, 0f, -8f);
        var breadShop = GameObject.Find("Bread Shop");
        shop = breadShop ? breadShop.transform.position : boxPosition;
        broom = FindAnyObjectByType<MagicBroom>();
        broomMark = broom.transform.position;
        broomDirection = TowardCenter(broomMark);
        heroCart = FindAnyObjectByType<ShoppingCart>();
        var exit = FindAnyObjectByType<ExitZone>();
        exitPoint = exit.GetComponent<Collider>() ? exit.GetComponent<Collider>().bounds.center : exit.transform.position;
        if (GameAudio.I) musicLevel = GameAudio.I.bgmVolume;

        string directory = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Recordings", "Shorts-" + DateTime.Now.ToString("yyyyMMdd-HHmmss")));
        Directory.CreateDirectory(directory);
        for (episode = 0; episode < ShortNames.Length; episode++)
        {
            if (retakeShorts && episode != 0 && episode != 3) continue;
            clock = 0;
            shot = -1;
            framedShot = -1;
            showShortEnd = false;
            Time.timeScale = 1;
            if (GameAudio.I) GameAudio.I.bgmVolume = musicLevel * (episode == 0 ? 0.85f : 0.52f);
            ShortShot();
            yield return null;

            var settings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
            var movie = ScriptableObject.CreateInstance<MovieRecorderSettings>();
            movie.name = ShortNames[episode];
            movie.EncoderSettings = new CoreEncoderSettings {
                Codec = CoreEncoderSettings.OutputCodec.MP4,
                EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High
            };
            movie.ImageInputSettings = new GameViewInputSettings { OutputWidth = 1080, OutputHeight = 1920 };
            string path = Path.Combine(directory, $"{episode + 1:00}-{ShortNames[episode]}");
            movie.OutputFile = path;
            settings.AddRecorderSettings(movie);
            settings.FrameRate = 30f;
            settings.SetRecordModeToFrameInterval(0, ShortSeconds[episode] * 30 - 1);
            recorder = new RecorderController(settings);
            recorder.PrepareRecording();
            if (!recorder.StartRecording())
            {
                Debug.LogError("101CM short Recorder failed: " + path);
                yield break;
            }

            int frame = 0;
            while (recorder.IsRecording() && frame <= ShortSeconds[episode] * 30 + 30)
            {
                clock = frame / 30f;
                ShortShot();
                yield return null;
                frame++;
            }
            recorder.StopRecording();
            recorder = null;
            Destroy(movie);
            Destroy(settings);
            Time.timeScale = 1;
            Debug.Log("101CM short saved: " + path + ".mp4");
            yield return null;
        }
        Debug.Log("101CM shorts complete: " + directory);
    }

    static Vector3 TowardCenter(Vector3 position)
    {
        var direction = Vector3.ProjectOnPlane(-position, Vector3.up).normalized;
        return direction == Vector3.zero ? Vector3.forward : direction;
    }

    void ShortShot()
    {
        switch (episode)
        {
            case 0: DayShot(); break;
            case 1: BroomShot(); break;
            case 2: MukbangShot(); break;
            case 3: PinballShot(); break;
            case 4: ColorShot(); break;
        }
    }

    void DayShot()
    {
        if (clock < 6f)
        {
            if (Cut(0))
            {
                Place(start + TowardCenter(start) * 4.2f, 2.55f);
                Face(Vector3.zero);
                body.linearVelocity = TowardCenter(start) * 2.8f;
                GameAudio.Jump();
            }
            if (clock >= 1.2f && shot == 0) { shot = 1; cat.Emote(0); }
            Close(3.9f, 67f - clock * 5f, 21f);
        }
        else if (clock < 12.5f)
        {
            if (Cut(2))
            {
                Place(bench + TowardCenter(bench) * 1.35f);
                Face(bench);
                cat.Emote(0);
            }
            Close(3.4f, -30f + (clock - 6f) * 4f, 19);
        }
        else if (clock < 18.5f)
        {
            if (Cut(3))
            {
                Vector3 cart = heroCart.transform.position;
                var inward = TowardCenter(cart);
                Place(cart + inward * 2f);
                Face(cart);
                cat.Emote(1);
            }
            Vector3 cartNow = heroCart.transform.position;
            if (Vector3.Distance(cat.transform.position, cartNow) < 5.5f)
            {
                Vector3 center = Vector3.Lerp(cat.transform.position, cartNow, 0.38f) + Vector3.up * 0.55f;
                Orbit(center, 6.6f, 54f, cat.visual.yaw + 28f, 47f);
            }
            else Close(4.1f, 42f, 34f);
        }
        else
        {
            if (Cut(4))
            {
                Place(shop + TowardCenter(shop) * 3.4f);
                Face(Vector3.zero);
                cat.Emote(0);
            }
            if (clock >= 21.3f && shot == 4) { shot = 5; cat.Emote(3); }
            Close(3.25f, -24f + (clock - 18.5f) * 5f, 18);
        }
    }

    void ResetBroomMark()
    {
        if (broom) broom.enabled = false;
        if (broom) broom.transform.position = broomMark;
        Place(broomMark + broomDirection * 1.05f);
        Face(broomMark);
    }

    void BroomShot()
    {
        int take = clock < 6.6f ? 0 : clock < 13.8f ? 1 : 2;
        float local = clock - (take == 0 ? 0 : take == 1 ? 6.6f : 13.8f);
        if (shot != take && shot != 10 + take) { shot = take; ResetBroomMark(); }
        if (take < 2 && local >= 0.9f && shot == take)
        {
            // Keep the cut ID stable while triggering the same stunt once for each angle.
            shot = 10 + take;
            cat.InputEnabled = true;
            cat.SweptByBroom(broomMark, broomDirection);
            cat.InputEnabled = false;
        }
        Close(take == 1 ? 6.8f : 6f, take == 1 ? -74f : 63f, take == 1 ? 30f : 23f);
        if (take == 2 && broom) broom.enabled = false;
    }

    void StageSnack(FoodType type, float speed = 0.45f)
    {
        Place(foodMark);
        Face(foodMark + Vector3.back * 2f);
        Time.timeScale = speed;
        var food = Food.Create(type, cat.visual.BitePoint + Vector3.back * 0.9f, game.foodRoot, false);
        food.Eat(cat);
    }

    void MukbangShot()
    {
        int take = Mathf.Min(4, Mathf.FloorToInt(clock / 4f));
        if (shot != take && shot != 10 + take)
        {
            shot = take;
            Place(foodMark);
            Face(foodMark + Vector3.back * 2f);
        }
        float local = clock - take * 4f;
        if (take < 4 && local >= 0.8f && shot == take)
        {
            shot = 10 + take;
            StageSnack(Snacks[take], 0.33f);
        }
        Close(2.25f, take == 1 ? -15f : take == 2 ? 18f : 4f, 10f);
    }

    void PinballShot()
    {
        if (broom) broom.enabled = true;
        if (clock < 7.1f)
        {
            int hit = clock < 3.65f ? 0 : 1;
            if (Cut(hit))
            {
                for (int i = 0; i < 3; i++) cat.AddFollower();
                CartHit();
                cat.InputEnabled = false;
            }
            Close(clock % 3.65f < 1.5f ? 6.1f : 4.4f, hit == 0 ? 56f : -63f, 34f);
        }
        else if (clock < 10.7f)
        {
            if (Cut(2))
            {
                Place(boxPosition + TowardCenter(boxPosition) * 1.35f);
                Face(boxPosition);
                var stack = FindObjectsByType<SnackBoxStack>()
                    .OrderBy(b => (b.transform.position - boxPosition).sqrMagnitude).First();
                typeof(SnackBoxStack).GetMethod("Collapse", BindingFlags.Instance | BindingFlags.NonPublic)
                    ?.Invoke(stack, new object[] { cat.transform.position });
                body.linearVelocity = TowardCenter(boxPosition) * 2.5f + Vector3.up * 2.7f;
            }
            Vector3 center = Vector3.Lerp(cat.transform.position, boxPosition, 0.33f) + Vector3.up * 0.45f;
            float yaw = Mathf.Atan2(-boxPosition.x, -boxPosition.z) * Mathf.Rad2Deg + 148f;
            Orbit(center, 7.9f, 61f, yaw, 49f);
        }
        else
        {
            int bite = Mathf.Min(2, Mathf.FloorToInt((clock - 10.7f) / 1.4f));
            if (Cut(3 + bite)) StageSnack(Snacks[bite], 0.85f);
            Close(3.3f, bite % 2 == 0 ? 24f : -22f, 20);
        }
    }

    void ColorShot()
    {
        if (clock < 7f)
        {
            if (Cut(0))
            {
                var mark = game.lastPieceSpawn.position;
                storyCat = Food.Create(FoodType.LastPiece, mark, game.foodRoot, false);
                Place(mark + TowardCenter(mark) * 2.6f);
                Face(mark);
                cat.Emote(1);
            }
            if (clock < 2.3f || clock > 4.4f)
                Orbit(storyCat.FocusPoint, 3f, 15, 160f + clock * 3f, 45);
            else Close(2.15f, -13f, 10f);
        }
        else if (clock < 12f)
        {
            if (Cut(1)) cat.Emote(0);
            SafeMove(storyCat.transform.position, 0.22f);
            Close(4.7f, 135f, 23f);
        }
        else if (clock < 22f)
        {
            if (Cut(2))
            {
                Place(gate + TowardCenter(gate) * 3.5f);
                Face(gate);
                if (cat.FollowerCount < 3)
                    for (int i = 0; i < 4; i++) cat.AddFollower();
                storyCat.Eat(cat);
            }
            Close(4.3f, 68f - (clock - 12f) * 13f, 22f);
        }
        else
        {
            if (Cut(3))
            {
                cat.InputEnabled = false;
                cat.Emote(0);
            }
            if (clock < 26f) SafeMove(exitPoint, 0.55f);
            else cat.AutoMove = null;
            Close(4.5f, clock < 25f ? 45f : -18f, 18f);
            showShortEnd = clock >= 26f;
        }
    }

    void DrawShortGraphics()
    {
        if (!showShortEnd) return;
        float alpha = Mathf.Clamp01((clock - 26f) * 2.4f);
        GUI.color = new Color(0.12f, 0.08f, 0.19f, alpha * 0.83f);
        GUI.DrawTexture(new Rect(0, Screen.height * 0.72f, Screen.width, Screen.height * 0.28f), Texture2D.whiteTexture);
        GUI.color = new Color(1, 1, 1, alpha);
        var style = new GUIStyle(GUI.skin.label) {
            alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = Mathf.RoundToInt(Screen.width * 0.104f)
        };
        GUI.Label(new Rect(0, Screen.height * 0.75f, Screen.width, Screen.height * 0.085f), "101CM", style);
        style.fontSize = Mathf.RoundToInt(Screen.width * 0.048f);
        GUI.Label(new Rect(0, Screen.height * 0.84f, Screen.width, Screen.height * 0.065f), "WATCH THE FULL TRAILER", style);
        GUI.color = Color.white;
    }
}
#endif
