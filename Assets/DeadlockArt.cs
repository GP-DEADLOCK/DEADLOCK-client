using System;
using UnityEngine;

public sealed partial class DeadlockView
{
    const float LayoutWidth = 1280, LayoutHeight = 750, RowRatio = .63f;
    const float MapLeft = 16, MapTop = 64, MapWidth = LayoutWidth - 2 * MapLeft;
    const float MapHeight = 557;
    const int FrameSize = 256, Pitch = 264;
    readonly Sprite[] artwork = new Sprite[64];
    static readonly Color MapBackground = new Color32(25, 25, 25, 255);
    static readonly Color ClosedExit = new Color32(255, 116, 126, 255);
    readonly SpriteRenderer[] fixtures = new SpriteRenderer[Native.Cells];
    readonly SpriteRenderer[,] glints = new SpriteRenderer[Native.Cells, 3];
    SpriteRenderer architecture;
    Texture2D architectureTexture;
    Sprite architectureSprite;
    readonly Vector2[] formerPosition = new Vector2[6];
    readonly float[] gait = new float[6], fireUntil = new float[2], maxZombieHp = new float[4];
    readonly Vector2[] renderedPosition = new Vector2[6];
    readonly int[] zombieFace = new int[4];
    readonly int[] furnitureArt = { 7, 7, 8, 9, 57, 56, 13, 15, 58 };
    readonly int[] decorationArt = { -1, 9, 59, 8, 57, 5, 7, 3, 4, 56, 60, 58, 15, 61, 62, 52, 63 };
    readonly SpriteRenderer[] bodies = new SpriteRenderer[6], shadows = new SpriteRenderer[6];
    readonly SpriteRenderer[] effects = new SpriteRenderer[6];
    readonly SpriteRenderer[] weapons = new SpriteRenderer[2];
    Texture2D atlas;
    Material worldMaterial;
    GameObject lab;
    Camera mapCamera;
    float openedAt, noticeIconUntil;
    int lastNoticeKind;
    bool sawOpen, seededArt;
    GUIStyle display, title, text, caption, center, action;

    static float LayoutScale => Mathf.Max(.01f, Mathf.Min(Screen.width / LayoutWidth, Screen.height / LayoutHeight));
    static Vector2 LayoutOffset => new((Screen.width - LayoutWidth * LayoutScale) * .5f,
        (Screen.height - LayoutHeight * LayoutScale) * .5f);

    void InitializeArt()
    {
        atlas = Resources.Load<Texture2D>("LabAtlas");
        if (atlas == null)
        {
            error = "Missing laboratory artwork (Resources/LabAtlas).";
            return;
        }
        for (int i = 0; i < artwork.Length; ++i)
        {
            artwork[i] = Sprite.Create(atlas, AtlasRect(i),
                new Vector2(.5f, .5f), FrameSize, 0, SpriteMeshType.FullRect);
        }

        mapCamera = Camera.main;
        if (mapCamera == null)
        {
            var cameraObject = new GameObject("Laboratory Camera", typeof(Camera), typeof(AudioListener));
            cameraObject.transform.SetParent(transform, false);
            mapCamera = cameraObject.GetComponent<Camera>();
        }
        mapCamera.orthographic = true;
        mapCamera.clearFlags = CameraClearFlags.SolidColor;
        mapCamera.backgroundColor = MapBackground;
        var shader = Shader.Find("Sprites/Default");
        if (shader != null) worldMaterial = new Material(shader);
        lab = new GameObject("Laboratory Art");
        lab.transform.SetParent(transform, false);
        architecture = AddSprite("Connected laboratory walls and floors", -300);
        for (int i = 0; i < bodies.Length; ++i)
        {
            bodies[i] = AddSprite($"Actor {i + 1}");
            shadows[i] = AddSprite($"Actor shadow {i + 1}", -70);
            shadows[i].sprite = artwork[48];
            effects[i] = AddSprite($"Actor effect {i + 1}", 1000);
            if (i < weapons.Length) weapons[i] = AddSprite($"Sidearm {i + 1}");
        }
        SetArtVisible(false);
    }

    SpriteRenderer AddSprite(string objectName, int order = 0)
    {
        var sprite = new GameObject(objectName).AddComponent<SpriteRenderer>();
        sprite.transform.SetParent(lab.transform, false);
        if (worldMaterial != null) sprite.sharedMaterial = worldMaterial;
        sprite.sortingOrder = order;
        return sprite;
    }

    void ResetArt()
    {
        seededArt = false;
        sawOpen = false;
        openedAt = noticeIconUntil = 0;
        Array.Clear(gait, 0, gait.Length);
        Array.Clear(fireUntil, 0, fireUntil.Length);
        Array.Clear(zombieFace, 0, zombieFace.Length);
        Array.Clear(maxZombieHp, 0, maxZombieHp.Length);
    }

    void SetArtVisible(bool visible)
    {
        if (lab != null) lab.SetActive(visible);
    }

    void RefreshArt()
    {
        if (lab == null) return;
        float now = Time.unscaledTime;
        if (!sawOpen && snapshot.progress >= 1)
        {
            sawOpen = true;
            openedAt = now;
        }
        if (architectureSprite == null) BuildArchitecture();
        RefreshTiles(now);
        RefreshActors(now);
        seededArt = true;
        SetArtVisible(true);
    }

    static Rect AtlasRect(int index) => new(index % 8 * Pitch + 4, (7 - index / 8) * Pitch + 4, FrameSize, FrameSize);

    void LateUpdate()
    {
        if (!active || architectureSprite == null) return;
        float scale = LayoutScale;
        Vector2 offset = LayoutOffset;
        Rect viewport = new(offset.x + MapLeft * scale,
            Screen.height - offset.y - MapBottom * scale, MapWidth * scale, MapHeight * scale);
        mapCamera.pixelRect = viewport;
        mapCamera.aspect = viewport.width / viewport.height;
        Bounds bounds = architecture.bounds;
        mapCamera.orthographicSize = Mathf.Max(bounds.extents.y + 1.25f,
            (bounds.extents.x + 1.25f) / mapCamera.aspect);
        mapCamera.transform.SetPositionAndRotation(bounds.center + Vector3.back * 10, Quaternion.identity);
    }

    void BuildArchitecture()
    {
        const int resolution = 32;
        int width = Native.Width * resolution, height = Native.Height * resolution;
        var colors = new Color32[width * height];
        Color32 floor = new(48, 48, 48, 255), alternate = new(53, 53, 53, 255),
            grout = new(41, 41, 41, 255), face = new(80, 80, 80, 255),
            outline = new(34, 34, 34, 255), outside = MapBackground;
        bool Wall(int x, int y) => x < 0 || x >= Native.Width || y < 0 || y >= Native.Height ||
            snapshot.tiles[y * Native.Width + x] == 1;
        for (int y = 0; y < Native.Height; ++y)
        for (int x = 0; x < Native.Width; ++x)
        {
            int i = y * Native.Width + x;
            bool wall = Wall(x, y);
            bool left = !Wall(x - 1, y), right = !Wall(x + 1, y);
            bool top = !Wall(x, y - 1), bottom = !Wall(x, y + 1);
            for (int py = 0; py < resolution; ++py)
            for (int px = 0; px < resolution; ++px)
            {
                Color32 color;
                if (wall)
                {
                    int edge = Mathf.Min(left ? px : resolution, right ? resolution - 1 - px : resolution);
                    edge = Mathf.Min(edge, Mathf.Min(top ? py : resolution, bottom ? resolution - 1 - py : resolution));
                    bool border = x < 2 || x >= Native.Width - 2 || y < 2 || y == Native.Height - 1;
                    color = edge < 4 ? outline : border && edge == resolution ? outside : face;
                }
                else
                {
                    int stagger = (y / 2) % 2;
                    color = (x + stagger) % 2 == 0 && px < 2 || y % 2 == 0 && py < 2
                        ? grout : ((x + stagger) / 2 + y / 2) % 3 == 0 ? alternate : floor;
                }
                colors[(height - 1 - y * resolution - py) * width + x * resolution + px] = color;
            }
        }
        architectureTexture = new Texture2D(width, height, TextureFormat.RGBA32, true)
        {
            filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp
        };
        architectureTexture.SetPixels32(colors);
        architectureTexture.Apply(true, true);
        architectureSprite = Sprite.Create(architectureTexture, new Rect(0, 0, width, height),
            Vector2.zero, resolution, 0, SpriteMeshType.FullRect);
        architecture.sprite = architectureSprite;
        architecture.transform.localPosition = World(0, Native.Height);
        architecture.transform.localScale = new Vector3(1, RowRatio, 1);
    }

    static Vector3 World(float x, float y) => new(x, -y * RowRatio, 0);

    void RefreshTiles(float now)
    {
        for (int i = 0; i < Native.Cells; ++i)
        {
            int x = i % Native.Width, y = i / Native.Width, tile = snapshot.tiles[i];
            int appearance = snapshot.appearance[i];
            int decoration = appearance >> 12;
            bool generator = tile == 4 && (appearance & 0x200) == 0;
            bool wideGenerator = generator && i + 1 < Native.Cells && (snapshot.appearance[i + 1] & 0x200) != 0;
            bool running = generator && snapshot.phase == 3;
            int prop = decoration > 0 && decoration < decorationArt.Length ? decorationArt[decoration] : tile switch
            {
                2 or 3 => furnitureArt[(appearance >> 4) & 15],
                4 when generator => wideGenerator ? sawOpen ? 2 : running ? 1 : 0 : 10,
                5 => sawOpen ? 17 + Mathf.Clamp((int)((now - openedAt) * 9), 0, 2) : 16,
                6 => 11, 7 => 12, 8 => 13, 9 => 14, 10 => 15, _ => -1
            };
            if (prop >= 0)
            {
                var art = fixtures[i] ??= AddSprite($"Fixture {x},{y}", 20 + y * 12);
                Color tint = tile == 3 ? new Color(.76f, .76f, .76f) :
                    decoration > 0 ? new Color(.82f, .84f, .86f) : Color.white;
                Art(art, prop, World(x + (wideGenerator ? 1 : .5f), y + .43f),
                    tile == 5 ? 1.70f : generator ? 1.55f : tile is 2 or 3 ? 1.15f : 1.04f, tint);
                if (wideGenerator)
                {
                    art.transform.localScale = new Vector3(2.05f, 1.80f, 1);
                    art.transform.localPosition += Vector3.up * (.19f + (running ? Mathf.Sin(now * 26) * .028f : 0));
                }
            }
            else if (fixtures[i] != null) fixtures[i].enabled = false;

            for (int star = 0; star < 3; ++star)
            {
                if (tile == 2)
                {
                    var sparkle = glints[i, star] ??= AddSprite($"Search star {x},{y}/{star}", 30 + y * 12);
                    float pulse = .5f + Mathf.Sin((now + star * .20f) * Mathf.PI * 2 + i * .71f) * .5f;
                    Vector3 position = World(x + .22f + star * .29f, y - (star == 1 ? .37f : .13f));
                    Art(sparkle, 49, position, (star == 1 ? .37f : .20f) + pulse * .15f,
                        new Color(1, .87f, .54f, .48f + pulse * .52f));
                }
                else if (running && star == 0)
                {
                    var lamp = glints[i, 0] ??= AddSprite($"Generator lamp {x},{y}", 30 + y * 12);
                    float pulse = .5f + Mathf.Sin(now * 9) * .5f;
                    Art(lamp, 53, fixtures[i].transform.localPosition + new Vector3(.43f, -.12f),
                        .23f, new Color(1, .68f, .25f, pulse));
                }
                else if (glints[i, star] != null) glints[i, star].enabled = false;
            }

        }
    }

    void Art(SpriteRenderer renderer, int index, Vector3 position, float scale, Color tint)
    {
        renderer.enabled = true;
        renderer.sprite = artwork[index];
        renderer.color = tint;
        renderer.transform.localPosition = position;
        renderer.transform.localScale = new Vector3(scale, scale, 1);
    }

    void RefreshActors(float now)
    {
        for (int i = 0; i < 6; ++i)
        {
            var a = snapshot.actors[i];
            bool isPlayer = i < 2;
            bool stun = !isPlayer && a.ai == 3;
            var position = new Vector2(a.x, a.y);
            var delta = seededArt ? position - formerPosition[i] : Vector2.zero;
            formerPosition[i] = position;
            if (a.escaped != 0 || (isPlayer && a.hp <= 0))
            {
                bodies[i].enabled = shadows[i].enabled = effects[i].enabled = false;
                if (isPlayer) weapons[i].enabled = false;
                continue;
            }
            if (!isPlayer)
            {
                maxZombieHp[i - 2] = Mathf.Max(maxZombieHp[i - 2], a.hp);
                if (Mathf.Abs(delta.x) > .001f) zombieFace[i - 2] = delta.x < 0 ? 1 : 0;
            }
            bool moving = delta.sqrMagnitude > .000004f && !stun;
            gait[i] = moving ? gait[i] + delta.magnitude * 2.9f : 0;
            int step = moving ? ((int)(gait[i] * 3) % 3) : 1;
            int facing = Mathf.Abs(a.fx) > Mathf.Abs(a.fy) ? (a.fx > 0 ? 1 : 2) : (a.fy < 0 ? 3 : 0);
            bool firing = isPlayer && now < fireUntil[i];
            float recoil = firing ? (fireUntil[i] - now) * 1.7f : 0;
            float lunge = !isPlayer && a.ai == 1 ? Mathf.Sin(now * 17 + i) * 8 : 0;
            int frame = isPlayer ? 20 + i * 12 + facing * 3 + step : a.ai == 1 ? 47 : 44 + step;
            Color tint = now < flashUntil[i] ? Color.Lerp(Color.white, flashColor[i], .62f) :
                stun ? new Color(.73f, .77f, .88f) : Color.white;
            renderedPosition[i] = seededArt
                ? Vector2.Lerp(renderedPosition[i], position, 1 - Mathf.Exp(-24 * Time.unscaledDeltaTime))
                : position;
            Vector3 feet = World(renderedPosition[i].x, renderedPosition[i].y);
            Art(shadows[i], 48, feet + Vector3.down * .19f, .77f, Color.white);
            Vector3 center = feet + Vector3.up * (.35f + (moving ? Mathf.Abs(Mathf.Sin(gait[i] * 9)) * .08f : 0))
                + new Vector3(-a.fx * recoil, a.fy * recoil, 0);
            Art(bodies[i], frame, center, isPlayer ? 1.65f : 1.50f, tint);
            bodies[i].sortingOrder = 20 + Mathf.RoundToInt(a.y * 12);
            bodies[i].flipX = !isPlayer && zombieFace[i - 2] != 0;
            float sway = moving ? Mathf.Sin(gait[i] * 6.283185f) * 4f : 0;
            bodies[i].transform.localRotation = Quaternion.Euler(0, 0, stun ? -16 : lunge + sway);
            if (isPlayer)
            {
                weapons[i].enabled = firing;
                if (firing)
                {
                    Art(weapons[i], 55, center + new Vector3(a.fx * .39f, -a.fy * .39f, 0), .46f, Color.white);
                    weapons[i].sortingOrder = bodies[i].sortingOrder + 1;
                    weapons[i].transform.localRotation = Quaternion.Euler(0, 0,
                        Mathf.Atan2(-a.fy, a.fx) * Mathf.Rad2Deg);
                }
            }
            effects[i].enabled = firing || stun;
            if (stun || firing)
            {
                Vector3 effectPosition = stun
                    ? center + new Vector3(Mathf.Sin(now * 8 + i) * .27f, .45f, 0)
                    : center + new Vector3(a.fx * .53f, -.53f * a.fy, 0);
                Art(effects[i], stun ? 49 : 50, effectPosition, stun ? .23f : .53f, Color.white);
                effects[i].transform.localRotation = Quaternion.Euler(0, 0, now * 370);
            }
        }
    }

    void AnimateEvent(Native.Event e)
    {
        if (e.kind == 3 && !sawOpen)
        {
            sawOpen = true;
            openedAt = Time.unscaledTime;
        }
        if (e.kind == 4 && e.actor >= 0 && e.actor < 2) fireUntil[e.actor] = Time.unscaledTime + .15f;
        if (e.kind == 1 || e.kind == 2 || e.kind == 3 || e.kind == 6 || e.kind == 7 || e.kind == 8 || e.kind == 9 || e.kind == 11 || e.kind == 12)
        {
            lastNoticeKind = e.kind;
            noticeIconUntil = Time.unscaledTime + 3;
        }
    }

    void DisposeArt()
    {
        if (worldMaterial != null) Destroy(worldMaterial);
        if (architectureSprite != null) Destroy(architectureSprite);
        if (architectureTexture != null) Destroy(architectureTexture);
        foreach (Sprite sprite in artwork) if (sprite != null) Destroy(sprite);
    }
}
