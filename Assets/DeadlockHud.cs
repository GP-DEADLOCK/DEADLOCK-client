using UnityEngine;

public sealed partial class DeadlockView
{
    static readonly Color Paper = new(.9f, .94f, .98f);
    static readonly Color Panel = new(.09f, .12f, .19f);
    static readonly Color Edge = new(.22f, .28f, .39f);
    static readonly Color Gold = new(1, .83f, .48f);
    static readonly Color Danger = new(1, .41f, .45f);
    const float MapBottom = MapTop + MapHeight;

    void OnGUI()
    {
        if (display == null)
        {
            display = Style(94, true);
            title = Style(33, true);
            text = Style(21, true);
            caption = Style(16, false);
            center = Style(16, true, TextAnchor.MiddleCenter);
            action = Style(25, true, TextAnchor.MiddleCenter);
        }
        float scale = LayoutScale;
        Vector2 offset = LayoutOffset;
        if (active && lab != null)
        {
            Box(new Rect(0, 0, Screen.width, offset.y + MapTop * scale), Ink);
            float bottom = offset.y + MapBottom * scale;
            Box(new Rect(0, bottom, Screen.width, Screen.height - bottom), Ink);
            float side = offset.x + MapLeft * scale;
            Box(new Rect(0, 0, side, Screen.height), Ink);
            Box(new Rect(Screen.width - side, 0, side, Screen.height), Ink);
        }
        else Box(new Rect(0, 0, Screen.width, Screen.height), Ink);
        GUI.matrix = Matrix4x4.TRS(offset, Quaternion.identity, new Vector3(scale, scale, 1));
        if (!active)
        {
            TitleScreen();
            return;
        }
        BarTop();
        WorldLabels();
        BarBottom();
        if (snapshot.phase >= 5) Results();
    }

    static GUIStyle Style(int size, bool bold, TextAnchor anchor = TextAnchor.MiddleLeft) =>
        new(GUI.skin.label) { fontSize = size, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal, alignment = anchor };

    void TitleScreen()
    {
        Plate(new Rect(26, 24, 1228, 699), Panel, 24);
        for (int y = 0; y < 5; ++y)
            for (int x = 0; x < 5; ++x)
                Icon(Mathf.Min(5, 1 + x / 2), new Rect(711 + x * 99, 103 + y * 74, 99, 74),
                    new Color(.70f, .84f, .94f, .26f));
        Icon(52, new Rect(1120, 76, 95, 95), new Color(.77f, .86f, .94f, .73f));
        Icon(53, new Rect(762, 60, 125, 125), Color.white);
        Icon(16, new Rect(1065, 152, 121, 121), new Color(.72f, .78f, .87f, 1));
        Icon(48, new Rect(709, 461, 437, 90), Color.white);
        Icon(21, new Rect(692, 192, 268, 268), Color.white);
        Icon(33, new Rect(892, 223, 245, 245), Color.white);
        Icon(45, new Rect(1040, 254, 182, 182), Color.white);
        Icon(49, new Rect(922, 158, 47, 47), Color.white);

        Label(new Rect(60, 69, 618, 40), "TWO-PLAYER LAB ESCAPE", text, Gold);
        Label(new Rect(65, 112, 625, 127), "DEADLOCK", display, new Color(.02f, .025f, .05f));
        Label(new Rect(60, 103, 625, 127), "DEADLOCK", display, Paper);
        Rule(new Rect(65, 235, 530, 5), Ice);
        Label(new Rect(65, 255, 580, 37), "Find the fuses. Bring the lab back online.", text, Paper);
        Label(new Rect(65, 290, 610, 30), "Get both players out before the lockdown.", caption, Muted);
        if (Button(new Rect(65, 359, 265, 59), "Start game", Ice)) Begin();
        if (error != null)
        {
            var wrap = new GUIStyle(caption) { wordWrap = true };
            Label(new Rect(65, 427, 594, 79), error, wrap, Danger);
        }
        Controls(63, 549, 558, "P1", Ice, "WASD", "F", "E", "Q", "R");
        Controls(656, 549, 558, "P2", Amber, "Arrows", "Num 1", "Num 2", "Num 3", "Num 4");
    }

    void Controls(float x, float y, float width, string name, Color color, params string[] keys)
    {
        Plate(new Rect(x, y, width, 137), Ink);
        Label(new Rect(x + 16, y + 8, 100, 30), name, text, color);
        string[] labels = { "Move", "Fire", "Interact", "Heal", "Barricade" };
        for (int i = 0; i < keys.Length; ++i)
        {
            float left = x + 16 + i * 105;
            Plate(new Rect(left, y + 43, 96, 38), Edge, 7);
            Label(new Rect(left, y + 43, 96, 38), keys[i], center, Paper);
            Label(new Rect(left, y + 84, 96, 28), labels[i], center, Muted);
        }
    }

    void BarTop()
    {
        Plate(new Rect(16, 8, 1248, 48), Panel, 11);
        Label(new Rect(32, 8, 216, 48), "DEADLOCK", title, Paper);
        int remaining = Mathf.CeilToInt(snapshot.remaining);
        Label(new Rect(249, 8, 104, 48), $"{remaining / 60:00}:{remaining % 60:00}", title, remaining < 30 ? Danger : Gold);
        Label(new Rect(367, 8, 100, 48), $"FUSE {snapshot.fuses}/{snapshot.required}", caption, Paper);
        for (int i = 0; i < Mathf.Min(snapshot.required, 6); ++i)
            Icon(51, new Rect(463 + i * 31, 13, 34, 34), i < snapshot.fuses ? Color.white : new Color(.42f, .48f, .57f, .58f));
        string stage = snapshot.phase switch { 1 => "SEARCH THE LAB", 2 => "ASSEMBLE AT GENERATOR",
            3 => "RESTORE POWER", 4 => "EVACUATE", _ => "" };
        Label(new Rect(667, 9, 325, 46), stage, text, Paper);
        Label(new Rect(1068, 9, 176, 46), debug ? $"F3  Map v{snapshot.mapVersion} • {snapshot.workers} workers" : "F3  Path debug", caption, Muted);
        Rule(new Rect(MapLeft, MapTop - 2, MapWidth, 2), Edge);
        Rule(new Rect(MapLeft, MapBottom, MapWidth, 2), Edge);
    }

    static readonly (float x, float y, string name)[] Rooms =
    {
        (7.5f, 2.6f, "LABORATORY"), (23.5f, 2.6f, "RESEARCH"),
        (39.5f, 2.6f, "INFIRMARY"), (8.5f, 25.55f, "STORAGE"),
        (39.5f, 25.55f, "POWER")
    };

    Vector2 MapPoint(float x, float y) => Project(World(x, y));

    Vector2 Project(Vector3 world)
    {
        Vector3 pixel = mapCamera.WorldToScreenPoint(world);
        return (new Vector2(pixel.x, Screen.height - pixel.y) - LayoutOffset) / LayoutScale;
    }

    void WorldLabels()
    {
        Vector2 origin = new(MapLeft, MapTop);
        GUI.BeginGroup(new Rect(MapLeft, MapTop, MapWidth, MapHeight));
        foreach (var room in Rooms)
        {
            Vector2 point = MapPoint(room.x, room.y) - origin;
            var sign = new Rect(point.x - 64, point.y - 9, 128, 18);
            Box(sign, new Color(.07f, .11f, .16f, .86f), 5);
            Label(sign, room.name, center, Paper);
        }
        if (debug)
        {
            Vector2 first = MapPoint(0, 0) - origin;
            Vector2 size = MapPoint(1, 1) - origin - first;
            for (int i = 0; i < Native.Cells; ++i)
            {
                int tile = snapshot.tiles[i];
                if (tile == 0 || tile == 8 || (tile == 5 && sawOpen)) continue;
                float x = first.x + size.x * (i % Native.Width), y = first.y + size.y * (i / Native.Width);
                Box(new Rect(x, y, size.x, size.y), new Color(.92f, .25f, .28f, .21f));
            }
            Color grid = new(1, 1, 1, .18f);
            for (int y = 0; y <= Native.Height; ++y)
            {
                Vector2 left = MapPoint(0, y) - origin;
                Rule(new Rect(left.x, left.y, MapPoint(Native.Width, y).x - MapLeft - left.x, 1), grid);
            }
            for (int x = 0; x <= Native.Width; ++x)
            {
                Vector2 top = MapPoint(x, 0) - origin;
                Rule(new Rect(top.x, top.y, 1, MapPoint(x, Native.Height).y - MapTop - top.y), grid);
            }
        }
        for (int i = 0; i < bodies.Length; ++i)
        {
            var actor = snapshot.actors[i];
            Color marker = i < 2 ? (i == 0 ? Ice : Amber) : Color.HSVToRGB((i - 2) * .21f + .18f, .48f, 1);
            if (debug && i >= 2)
            {
                int route = (i - 2) * Native.Cells;
                for (int j = 0; j < snapshot.pathCounts[i - 2]; ++j)
                {
                    int at = snapshot.paths[route + j];
                    Vector2 waypoint = MapPoint(at % Native.Width + .5f, at / Native.Width + .5f) - origin;
                    Box(new Rect(waypoint.x - 2, waypoint.y - 2, 4, 4), marker, 2);
                }
                int goal = snapshot.paths[route + Native.Cells - 1] - 1;
                if (goal >= 0)
                {
                    Vector2 point = MapPoint(goal % Native.Width + .5f, goal / Native.Width + .5f) - origin;
                    Box(new Rect(point.x - 5, point.y - 5, 10, 10), marker, 2);
                }
            }
            if (!bodies[i].enabled || actor.escaped != 0 || actor.hp <= 0) continue;
            Bounds bounds = bodies[i].bounds;
            Vector2 head = Project(new Vector3(bounds.center.x, bounds.max.y, bounds.center.z)) - origin;
            string name = i < 2 ? $"P{i + 1}" : ((char)('A' + i - 2)).ToString();
            if (debug && i >= 2) name += " " + (actor.ai switch
            {
                0 => "Chase", 1 => "Attack", 2 => "Blocked", 3 => "Stunned",
                4 => "Patrol", 5 => "Search", _ => "?"
            });
            float width = debug && i >= 2 ? 92 : 28;
            var tag = new Rect(head.x - width / 2, head.y - 20, width, 16);
            Box(tag, Ink, 5);
            Label(tag, name, center, marker);
            Gauge(new Rect(head.x - 13, head.y - 5, 26, 5),
                actor.hp / Mathf.Max(1f, i < 2 ? snapshot.maxHp : maxZombieHp[i - 2]), marker);
            if (i < 2 && NearbyFurniture(actor))
            {
                var hint = new Rect(head.x + 17, head.y - 20, i == 0 ? 27 : 51, 19);
                Box(hint, Ink, 5);
                Label(hint, i == 0 ? "E" : "Num 2", center, Gold);
            }
        }
        GUI.EndGroup();
    }

    bool NearbyFurniture(Native.Actor actor)
    {
        int column = Mathf.FloorToInt(actor.x), row = Mathf.FloorToInt(actor.y);
        for (int y = Mathf.Max(row - 1, 0); y <= Mathf.Min(row + 1, Native.Height - 1); ++y)
            for (int x = Mathf.Max(column - 1, 0); x <= Mathf.Min(column + 1, Native.Width - 1); ++x)
            {
                if (snapshot.tiles[y * Native.Width + x] != 2) continue;
                if ((new Vector2(x + .5f - actor.x, y + .5f - actor.y)).sqrMagnitude < 1.55f)
                    return true;
            }
        return false;
    }

    void BarBottom()
    {
        float top = MapBottom + 10;
        PlayerCard(16, top, 0, Ice);
        PlayerCard(936, top, 1, Amber);
        Plate(new Rect(355, top, 570, 111), Panel);
        string objective = snapshot.phase switch
        {
            1 => "Search furniture marked with gold sparks.",
            2 => mounted ? "Interact again, then hold to restore power." : "Both players: approach the generator and mount the fuses.",
            3 => $"P{snapshot.operatorId + 1}: Hold interact to power the lab.",
            4 => "Green exit unlocked. Both players must get out.",
            _ => ""
        };
        Label(new Rect(371, top + 8, 545, 28), objective, caption, Paper);
        if (snapshot.phase == 3)
        {
            Gauge(new Rect(373, top + 44, 454, 15), snapshot.progress, Gold);
            Label(new Rect(838, top + 36, 76, 31), $"{snapshot.progress:P0}", text, Gold);
        }
        else
            Label(new Rect(371, top + 40, 545, 27), $"Shared stock    Ammo {snapshot.ammoStock}    Barricades {snapshot.barrierStock}", caption, Muted);
        if (Time.unscaledTime < noticeIconUntil && Time.unscaledTime < noticeUntil)
        {
            int icon = lastNoticeKind switch { 1 or 11 => 51, 3 => 10, 6 => 13, 7 => 11, 8 => 19, 9 => 14, _ => 8 };
            Icon(icon, new Rect(370, top + 72, 30, 30), Color.white);
            Label(new Rect(407, top + 72, 509, 30), notice, caption, lastNoticeKind == 2 ? Muted : Mint);
        }
    }

    void PlayerCard(float x, float y, int player, Color tint)
    {
        var actor = snapshot.actors[player];
        Plate(new Rect(x, y, 328, 111), Panel);
        Box(new Rect(x + 10, y + 10, 82, 91), Ink, 12);
        Icon(21 + player * 12, new Rect(x + 8, y + 6, 86, 86), Color.white);
        Label(new Rect(x + 21, y + 77, 60, 24), $"P{player + 1}", center, tint);
        Label(new Rect(x + 104, y + 9, 209, 27),
            actor.escaped != 0 ? "SAFE" : $"HP {actor.hp} / {snapshot.maxHp}", text, actor.escaped != 0 ? Mint : Paper);
        Gauge(new Rect(x + 106, y + 41, 207, 10), actor.hp / Mathf.Max(1f, snapshot.maxHp), tint);
        Stat(x + 106, y + 64, 11, actor.ammo);
        Stat(x + 174, y + 64, 14, actor.barriers);
        Stat(x + 242, y + 64, 13, actor.heals);
    }

    void Stat(float x, float y, int sprite, int value)
    {
        Icon(sprite, new Rect(x, y, 33, 33), Color.white);
        Label(new Rect(x + 34, y, 34, 33), value.ToString(), caption, Paper);
    }

    void Results()
    {
        Box(new Rect(0, 0, LayoutWidth, LayoutHeight), new Color(.02f, .03f, .055f, .80f));
        Plate(new Rect(359, 204, 562, 329), Panel, 24);
        bool win = snapshot.phase == 5;
        Icon(win ? 19 : 47, new Rect(582, 220, 116, 116), Color.white);
        Label(new Rect(389, 336, 502, 54), win ? "Escaped together" : "Lockdown complete",
            Style(40, true, TextAnchor.MiddleCenter), win ? Mint : Danger);
        Label(new Rect(379, 390, 523, 34),
            win ? "Both players made it out of the lab." : snapshot.remaining <= 0 ? "Time ran out." : "A player was overwhelmed.",
            center, Paper);
        if (Button(new Rect(516, 449, 248, 55), "Restart", win ? Mint : Ice)) Begin();
    }

    bool Button(Rect rect, string label, Color color)
    {
        bool hover = rect.Contains(Event.current.mousePosition);
        Box(new Rect(rect.x + 2, rect.y + 6, rect.width, rect.height), Color.black, 13);
        Box(rect, hover ? Color.Lerp(color, Color.white, .25f) : color, 13);
        Label(rect, label, action, Ink);
        return GUI.Button(rect, GUIContent.none, GUIStyle.none);
    }

    void Icon(int index, Rect rect, Color tint)
    {
        if (atlas == null) return;
        GUI.color = tint;
        Rect frame = AtlasRect(index);
        GUI.DrawTextureWithTexCoords(rect, atlas, new Rect(frame.x / atlas.width,
            frame.y / atlas.height, frame.width / atlas.width, frame.height / atlas.height), true);
        GUI.color = Color.white;
    }

    static void Gauge(Rect rect, float value, Color color)
    {
        Box(rect, Ink, 5);
        float width = (rect.width - 2) * Mathf.Clamp01(value);
        if (width > 0) Box(new Rect(rect.x + 1, rect.y + 1, width, rect.height - 2), color, 4);
    }
    static void Plate(Rect rect, Color color, float radius = 13)
    {
        Box(rect, Edge, radius);
        Box(new Rect(rect.x + 2, rect.y + 2, rect.width - 4, rect.height - 4), color, radius - 2);
    }
    static void Rule(Rect rect, Color color) => Box(rect, color);
    static void Box(Rect rect, Color color, float radius = 0)
    {
        if (rect.width <= 0 || rect.height <= 0) return;
        GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0,
            Mathf.Min(radius, Mathf.Min(rect.width, rect.height) / 2));
    }
    static void Label(Rect rect, string value, GUIStyle style, Color color)
    {
        style.normal.textColor = color;
        GUI.Label(rect, value, style);
    }
}
