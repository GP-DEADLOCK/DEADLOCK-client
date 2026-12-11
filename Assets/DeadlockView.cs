using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;

public sealed class DeadlockView : MonoBehaviour
{
    static readonly Color Ice = new(.34f, .9f, 1f);
    static readonly Color Amber = new(1f, .68f, .31f);
    static readonly Color Mint = new(.46f, 1f, .71f);
    static readonly Color Ink = new(.045f, .068f, .08f);
    static readonly Color Muted = new(.61f, .69f, .73f);
    static readonly int SnapshotBytes = Marshal.SizeOf<Native.Snapshot>();
    readonly Native.Event[] events = new Native.Event[32];
    readonly float[] flashUntil = new float[6];
    readonly Color[] flashColor = new Color[6];
    Native.Snapshot snapshot;
    AudioSource audioSource;
    AudioClip click, success, impact;
    Camera mapCamera;
    Tilemap floorPlan;
    Tile square;
    Material floorMaterial;
    Texture2D tileTexture;
    Sprite tileSprite;
    readonly int[] drawnTiles = new int[Native.Cells];
    string error, notice;
    float noticeUntil;
    bool active, debug, mounted;
    GUIStyle heading, body, small, center;
    [SerializeField] int fixedSeed = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (!FindAnyObjectByType<DeadlockView>())
            new GameObject("DEADLOCK").AddComponent<DeadlockView>();
    }

    void Awake()
    {
        audioSource = gameObject.AddComponent<AudioSource>();
        click = Tone(480, .08f);
        success = Tone(760, .2f);
        impact = Tone(135, .12f);
        CreateFloorPlan();
    }

    void CreateFloorPlan()
    {
        mapCamera = Camera.main;
        if (mapCamera == null) return;
        var shader = Shader.Find("Sprites/Default");
        if (shader == null) return;
        var grid = new GameObject("Laboratory Grid", typeof(Grid));
        grid.transform.SetParent(transform, false);
        grid.transform.localScale = new Vector3(1, .9f, 1);
        var layer = new GameObject("Laboratory Tiles", typeof(Tilemap), typeof(TilemapRenderer));
        layer.transform.SetParent(grid.transform, false);
        floorPlan = layer.GetComponent<Tilemap>();
        floorMaterial = new Material(shader);
        layer.GetComponent<TilemapRenderer>().sharedMaterial = floorMaterial;
        tileTexture = new Texture2D(1, 1);
        tileTexture.SetPixel(0, 0, Color.white);
        tileTexture.Apply();
        tileSprite = Sprite.Create(tileTexture, new Rect(0, 0, 1, 1), new Vector2(.5f, .5f), 40f / 39f);
        square = ScriptableObject.CreateInstance<Tile>();
        square.sprite = tileSprite;
        square.flags = TileFlags.None;
        Array.Fill(drawnTiles, -1);
        floorPlan.gameObject.SetActive(false);
    }

    void UpdateFloorPlan()
    {
        if (floorPlan == null) return;
        float scale = Mathf.Min(Screen.width / 1200f, Screen.height / 800f);
        if (scale <= 0) return;
        mapCamera.pixelRect = new Rect((Screen.width - 1200 * scale) / 2 + 80 * scale,
            (Screen.height - 800 * scale) / 2 + 156 * scale, 1040 * scale, 576 * scale);
        mapCamera.transform.SetPositionAndRotation(new Vector3(13, -7.2f, -10), Quaternion.identity);
        mapCamera.orthographic = true;
        mapCamera.orthographicSize = 7.2f;
        mapCamera.backgroundColor = Ink;
        for (int i = 0; i < Native.Cells; ++i)
        {
            int tile = snapshot.tiles[i];
            int key = tile == 5 && snapshot.progress >= 1 ? 10 : tile;
            if (drawnTiles[i] == key) continue;
            drawnTiles[i] = key;
            var cell = new Vector3Int(i % Native.Width, -1 - i / Native.Width, 0);
            floorPlan.SetTile(cell, square);
            floorPlan.SetColor(cell, TileColor(key));
        }
        floorPlan.gameObject.SetActive(true);
    }

    static AudioClip Tone(float frequency, float duration)
    {
        const int sampleRate = 24000;
        var samples = new float[(int)(sampleRate * duration)];
        for (int i = 0; i < samples.Length; ++i)
            samples[i] = .16f * Mathf.Sin(2 * Mathf.PI * frequency * i / sampleRate) * (1f - (float)i / samples.Length);
        var clip = AudioClip.Create("DEADLOCK tone", samples.Length, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    void Begin()
    {
        Stop();
        error = notice = null;
        mounted = false;
        Array.Clear(flashUntil, 0, flashUntil.Length);
        try
        {
            if (SnapshotBytes != 8644 || Marshal.SizeOf<Native.Input>() != 16 || Marshal.SizeOf<Native.Event>() != 12)
                throw new InvalidOperationException("Native ABI structure size mismatch.");
            uint seed = fixedSeed < 0 ? unchecked((uint)Environment.TickCount) : (uint)fixedSeed;
            if (Native.InitializeGame(IntPtr.Zero, 0) != 1 || Native.StartGame(seed) != 1 ||
                Native.GetGameSnapshot(out snapshot, SnapshotBytes) != 1)
                throw new InvalidOperationException("The native game could not start.");
            active = true;
            UpdateFloorPlan();
        }
        catch (Exception exception)
        {
            error = exception.Message;
            active = false;
            if (floorPlan != null) floorPlan.gameObject.SetActive(false);
            Release();
        }
    }

    void Update()
    {
        if (!active) return;
        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.f3Key.wasPressedThisFrame) debug = !debug;
        try
        {
            var a = keyboard == null ? default : Read(keyboard, false);
            var b = keyboard == null ? default : Read(keyboard, true);
            if (Native.SubmitPlayerInput(0, in a) != 1 || Native.SubmitPlayerInput(1, in b) != 1 ||
                Native.UpdateGame(Time.unscaledDeltaTime) != 1 ||
                Native.GetGameSnapshot(out snapshot, SnapshotBytes) != 1)
                throw new InvalidOperationException("Native tick failed.");
            UpdateFloorPlan();
            int count;
            do
            {
                count = Native.PollGameEvents(events, events.Length);
                for (int i = 0; i < count; ++i) Display(events[i]);
            } while (count == events.Length);
        }
        catch (Exception exception)
        {
            error = exception.Message;
            Stop();
        }
    }

    static Native.Input Read(Keyboard k, bool second)
    {
        var attack = second ? k.numpad1Key : k.fKey;
        var use = second ? k.numpad2Key : k.eKey;
        var heal = second ? k.numpad3Key : k.qKey;
        var build = second ? k.numpad4Key : k.rKey;
        return new Native.Input
        {
            x = (second ? k.rightArrowKey : k.dKey).isPressed.CompareTo((second ? k.leftArrowKey : k.aKey).isPressed),
            y = (second ? k.downArrowKey : k.sKey).isPressed.CompareTo((second ? k.upArrowKey : k.wKey).isPressed),
            held = (attack.isPressed ? 1 : 0) | (use.isPressed ? 2 : 0),
            pressed = (use.wasPressedThisFrame ? 2 : 0) | (heal.wasPressedThisFrame ? 4 : 0) | (build.wasPressedThisFrame ? 8 : 0)
        };
    }

    void Display(Native.Event e)
    {
        if (e.kind == 11) mounted = true;
        string player = e.actor < 0 ? "" : $"P{e.actor + 1}  ";
        string message = e.kind switch
        {
            1 => player + "Fuse recovered",
            2 => player + "Furniture is empty",
            3 => "Power restored. Exit unlocked.",
            6 => player + "Health restored",
            7 => player + "Supplies collected",
            8 => player + "Reached safety",
            9 => player + "Barricade placed",
            11 => "Fuses mounted. Interact again and hold to power up.",
            _ => null
        };
        if (message != null)
        {
            notice = message;
            noticeUntil = Time.unscaledTime + 3;
        }
        if (e.actor >= 0 && (e.kind == 4 || e.kind == 5 || e.kind == 6 || e.kind == 10))
        {
            flashUntil[e.actor] = Time.unscaledTime + .18f;
            flashColor[e.actor] = e.kind == 5 ? Color.red : e.kind == 6 ? Mint : Color.white;
        }
        var clip = e.kind == 1 || e.kind == 3 || e.kind == 8 ? success :
                   e.kind == 5 || e.kind == 10 ? impact : click;
        audioSource.PlayOneShot(clip);
    }

    void Stop()
    {
        if (!active) return;
        active = false;
        if (floorPlan != null) floorPlan.gameObject.SetActive(false);
        Release();
    }
    static void Release()
    {
        try { Native.ShutdownGame(); }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
        catch (BadImageFormatException) { }
    }
    void OnDestroy()
    {
        Stop();
        if (floorMaterial != null) Destroy(floorMaterial);
        if (square != null) Destroy(square);
        if (tileSprite != null) Destroy(tileSprite);
        if (tileTexture != null) Destroy(tileTexture);
    }
    void OnApplicationQuit() => Stop();

    void OnGUI()
    {
        if (heading == null)
        {
            heading = new GUIStyle(GUI.skin.label) { fontSize = 48, fontStyle = FontStyle.Bold };
            body = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold };
            small = new GUIStyle(GUI.skin.label) { fontSize = 16 };
            center = new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        }
        float scale = Mathf.Min(Screen.width / 1200f, Screen.height / 800f);
        GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 1200 * scale) / 2, (Screen.height - 800 * scale) / 2), Quaternion.identity, new Vector3(scale, scale, 1));
        if (active && floorPlan != null)
        {
            Box(new Rect(0, 0, 1200, 68), Ink);
            Box(new Rect(0, 644, 1200, 156), Ink);
            Box(new Rect(0, 68, 80, 576), Ink);
            Box(new Rect(1120, 68, 80, 576), Ink);
        }
        else Box(new Rect(0, 0, 1200, 800), Ink);
        if (!active)
        {
            Label(342, 168, 620, 75, "DEADLOCK", heading, Ice);
            Label(345, 252, 620, 45, "Find the fuses. Restore power. Escape together.", body, Color.white);
            Label(345, 326, 680, 30, "P1   WASD move   F fire   E interact   Q heal   R barricade", small, Ice);
            Label(345, 367, 680, 30, "P2   Arrows move   Num1 fire   Num2 interact   Num3 heal   Num4 barricade", small, Amber);
            if (GUI.Button(new Rect(345, 430, 235, 54), "Start game")) Begin();
            if (error != null) Label(345, 501, 760, 75, error, small, Color.red);
            return;
        }
        Label(68, 17, 300, 57, "DEADLOCK", body, Ice);
        var remaining = Mathf.CeilToInt(snapshot.remaining);
        Label(472, 18, 330, 45, $"Fuses {snapshot.fuses}/{snapshot.required}     {remaining / 60:00}:{remaining % 60:00}", body, Color.white);
        Label(935, 20, 200, 45, $"F3  Debug {(debug ? "ON" : "OFF")}", small, Muted);
        DrawMap();
        Player(0, 80, Ice);
        Player(1, 646, Amber);
        string objective = snapshot.phase switch
        {
            1 => "Interact with sparkling furniture to find fuses.",
            2 => mounted ? "Press interact again and hold to start the generator." :
                           "Both players approach GEN. Interact to mount the fuses.",
            3 => $"P{snapshot.operatorId + 1} holds interact. The partner can move and defend.",
            4 => "Both players must reach EXIT.",
            _ => ""
        };
        Label(80, 718, 770, 34, objective, small, Color.white);
        if (snapshot.phase == 3)
        {
            Box(new Rect(810, 729, 305, 12), Color.black);
            Box(new Rect(810, 729, 305 * snapshot.progress, 12), Mint);
            Label(1000, 700, 115, 28, $"{snapshot.progress:P0}", small, Mint);
        }
        else Label(805, 718, 330, 34, $"Ammo stock {snapshot.ammoStock}   Barricades {snapshot.barrierStock}", small, Muted);
        if (Time.unscaledTime < noticeUntil)
            Label(80, 750, 760, 32, notice, small, Mint);
        if (snapshot.phase >= 5)
        {
            Box(new Rect(360, 280, 480, 210), new Color(.025f, .045f, .07f, .97f));
            Label(390, 302, 420, 80, snapshot.phase == 5 ? "Escaped together" : "Mission failed",
                heading, snapshot.phase == 5 ? Mint : Amber);
            if (GUI.Button(new Rect(390, 401, 220, 48), "Restart")) Begin();
        }
    }

    static Rect Tile(float x, float y, float size = 40) => new(80 + x * 40, 68 + y * 36, size, size * .9f);
    static Color TileColor(int tile) => tile switch
    {
        1 => new Color(.29f,.37f,.42f),
        2 => new Color(.48f,.34f,.24f),
        3 => new Color(.25f,.23f,.21f),
        4 => Amber,
        5 => new Color(.60f,.20f,.24f),
        6 => Ice,
        7 => Amber,
        8 => Mint,
        9 => new Color(.79f,.43f,.18f),
        10 => Mint,
        _ => new Color(.09f,.14f,.17f)
    };
    void DrawMap()
    {
        for (int i = 0; i < Native.Cells; ++i)
        {
            int tile = snapshot.tiles[i];
            Rect r = Tile(i % Native.Width, i / Native.Width, 39);
            if (floorPlan == null) Box(r, TileColor(tile == 5 && snapshot.progress >= 1 ? 10 : tile));
            string tag = tile switch { 4 => "GEN", 5 => "EXIT", 6 => "AM", 7 => "BR", 8 => "+", 9 => "×", _ => "" };
            if (tag.Length > 0) Label(r.x, r.y, r.width, r.height, tag, center, Ink);
            if (tile == 2)
            {
                float wave = .55f + .45f * Mathf.Sin(Time.unscaledTime * 5 + i);
                Label(r.x, r.y, r.width, r.height, "✦", center, new Color(1, .9f, .5f, wave));
            }
        }
        for (int id = 0; id < snapshot.actors.Length; ++id)
        {
            var actor = snapshot.actors[id];
            if (actor.escaped != 0) continue;
            Color color = id < 2 ? (id == 0 ? Ice : Amber) : (actor.target == 0 ? Ice : Amber);
            if (debug && id >= 2)
            {
                for (int i = 0; i < snapshot.pathCounts[id - 2]; ++i)
                {
                    int step = snapshot.paths[(id - 2) * Native.Cells + i];
                    Box(Tile(step % Native.Width + .43f, step / Native.Width + .43f, 7), color);
                }
            }
            Rect icon = Tile(actor.x - .32f, actor.y - .34f, 26);
            Box(icon, id >= 2 ? (actor.ai == 3 ? Muted : new Color(.21f,.33f,.24f)) : color);
            if (id >= 2) Box(new Rect(icon.x, icon.y, icon.width, 4), color);
            if (Time.unscaledTime < flashUntil[id]) Box(icon, flashColor[id]);
            Label(icon.x, icon.y, icon.width, icon.height, id < 2 ? $"P{id+1}" : $"{(char)('A'+id-2)}", center, id < 2 ? Ink : Color.white);
            if (id < 2) Box(Tile(actor.x + actor.fx * .38f - .07f, actor.y + actor.fy * .38f - .07f, 6), color);
        }
        if (debug) Label(83, 643, 640, 28, $"Map version {snapshot.mapVersion}    Workers {snapshot.workers}    Paths {string.Join(" / ", snapshot.pathCounts)}", small, Mint);
    }
    void Player(int id, float x, Color color)
    {
        var a = snapshot.actors[id];
        Label(x, 672, 490, 32, $"P{id+1}  HP {a.hp}/{snapshot.maxHp}    Ammo {a.ammo}    Barricades {a.barriers}    Heal {a.heals}", small, color);
        Box(new Rect(x, 706, 470, 5), Color.black);
        Box(new Rect(x, 706, 470f * a.hp / snapshot.maxHp, 5), color);
    }
    static void Box(Rect rect, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = Color.white;
    }
    static void Label(float x, float y, float w, float h, string text, GUIStyle style, Color color)
    {
        style.normal.textColor = color;
        GUI.Label(new Rect(x, y, w, h), text, style);
    }
}

