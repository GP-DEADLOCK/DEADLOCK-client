using System.Runtime.InteropServices;

internal static class Native
{
    internal const int Width = 48, Height = 36, Cells = Width * Height, SnapshotSize = 41824;
    private const string Library = "Deadlock";
    [StructLayout(LayoutKind.Sequential)]
    internal struct Input { public int x, y, held, pressed; }
    [StructLayout(LayoutKind.Sequential)]
    internal struct Actor
    {
        public float x, y, fx, fy;
        public int hp, ammo, barriers, heals, escaped, target, ai;
    }
    [StructLayout(LayoutKind.Sequential)]
    internal struct Snapshot
    {
        public int phase, fuses, required, operatorId, mapVersion, ammoStock, barrierStock, workers, maxHp;
        public float remaining, progress;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 6)] public Actor[] actors;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = Cells)] public int[] tiles;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 4)] public int[] pathCounts;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 4 * Cells)] public int[] paths;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = Cells)] public int[] appearance;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 2)] public int[] interactTiles;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 2)] public int[] generatorNearby;
        public int fusesMounted;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 2)] public float[] searchProgress;
    }
    [StructLayout(LayoutKind.Sequential)]
    internal struct Event { public int kind, actor, value; }
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern int InitializeGame(System.IntPtr config, int bytes);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern int StartGame(uint seed);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern int SubmitPlayerInput(int player, in Input value);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern int UpdateGame(float elapsed);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern int GetGameSnapshot(out Snapshot output, int bytes);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern int PollGameEvents([Out] Event[] output, int capacity);
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern void RequestStopGame();
    [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern void ShutdownGame();
}
