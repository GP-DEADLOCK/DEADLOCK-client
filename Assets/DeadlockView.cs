using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class DeadlockView : MonoBehaviour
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
    string error, notice;
    float noticeUntil;
    bool active, debug, mounted;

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
        InitializeArt();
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
        ResetArt();
        try
        {
            if (SnapshotBytes != Native.SnapshotSize || Marshal.SizeOf<Native.Input>() != 16 || Marshal.SizeOf<Native.Event>() != 12)
                throw new InvalidOperationException("Native ABI structure size mismatch.");
            uint seed = fixedSeed < 0 ? unchecked((uint)Environment.TickCount) : (uint)fixedSeed;
            if (Native.InitializeGame(IntPtr.Zero, 0) != 1 || Native.StartGame(seed) != 1 ||
                Native.GetGameSnapshot(out snapshot, SnapshotBytes) != 1)
                throw new InvalidOperationException("The native game could not start. Use the DLL built for the 48 x 36 map.");
            active = true;
            RefreshArt();
        }
        catch (Exception exception)
        {
            error = exception.Message;
            active = false;
            SetArtVisible(false);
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
            int count;
            do
            {
                count = Native.PollGameEvents(events, events.Length);
                for (int i = 0; i < count; ++i) Display(events[i]);
            } while (count == events.Length);
            RefreshArt();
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
        AnimateEvent(e);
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
        SetArtVisible(false);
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
        DisposeArt();
    }
    void OnApplicationQuit() => Stop();
}
