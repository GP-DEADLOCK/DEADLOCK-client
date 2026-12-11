using System;
using System.Runtime.InteropServices;

static class AbiSmoke
{
    static void Require(bool condition, string test)
    {
        if (!condition) throw new InvalidOperationException(test);
    }

    public static int Main()
    {
        try
        {
            int bytes = Marshal.SizeOf<Native.Snapshot>();
            Require(bytes == Native.SnapshotSize && Marshal.SizeOf<Native.Input>() == 16 &&
                Marshal.SizeOf<Native.Actor>() == 44 && Marshal.SizeOf<Native.Event>() == 12, "ABI sizes");
            Require(Native.InitializeGame(IntPtr.Zero, 0) == 1 && Native.StartGame(42) == 1, "start");
            Require(Native.GetGameSnapshot(out var initial, bytes) == 1 && initial.workers == 6, "workers");
            Require(Native.GetGameSnapshot(out _, 8644) == 0, "old snapshot size rejected");
            int furniture = 4 + 4 * Native.Width;
            int doorway = 7 + 10 * Native.Width;
            int exit = 24 + 35 * Native.Width;
            int labBench = 3 + 2 * Native.Width;
            int generator = 43 + 31 * Native.Width;
            Require(initial.tiles[furniture] == 2 && (initial.appearance[furniture] & 15) == 1 &&
                initial.tiles[doorway] == 0 && (initial.appearance[doorway] & 256) != 0 &&
                initial.tiles[exit] == 5 && initial.paths.Length == 4 * Native.Cells, "48 by 36 coordinates and appearance ABI");
            Require(initial.tiles[labBench] == 11 && (initial.appearance[labBench] >> 12) == 1 &&
                initial.tiles[generator] == 4 && initial.tiles[generator + 1] == 4 &&
                (initial.appearance[generator + 1] & 0x200) != 0, "decoration and generator footprint ABI");
            var a = new Native.Input { x = -1, held = 1 };
            var b = new Native.Input { y = -1, held = 1 };
            Require(Native.SubmitPlayerInput(0, in a) == 1 && Native.SubmitPlayerInput(1, in b) == 1, "both inputs");
            Require(Native.UpdateGame(1f / 60) == 1, "tick");
            Require(Native.GetGameSnapshot(out var next, bytes) == 1 &&
                next.actors[0].x < initial.actors[0].x && next.actors[1].y < initial.actors[1].y, "round-trip coordinates");
            var events = new Native.Event[20];
            Require(Native.PollGameEvents(events, events.Length) == 2 &&
                events[0].kind == 4 && events[0].actor == 0 &&
                events[1].kind == 4 && events[1].actor == 1, "round-trip events and simultaneous fire");
            Require(initial.interactTiles.Length == 2 && initial.generatorNearby.Length == 2 &&
                initial.searchProgress.Length == 2 && initial.fusesMounted == 0, "interaction fields ABI");
            a = new Native.Input { pressed = 8 };
            Require(Native.SubmitPlayerInput(0, in a) == 1 && Native.UpdateGame(1f / 60) == 1, "build tick");
            Require(Native.GetGameSnapshot(out var placed, bytes) == 1 &&
                placed.interactTiles[0] >= 0 && placed.tiles[placed.interactTiles[0]] == 9 &&
                placed.actors[0].barriers == 1, "native barrier target and inventory");
            a = new Native.Input { pressed = 2 };
            Require(Native.SubmitPlayerInput(0, in a) == 1 && Native.UpdateGame(1f / 60) == 1, "recover tick");
            Require(Native.GetGameSnapshot(out var recovered, bytes) == 1 &&
                recovered.tiles[placed.interactTiles[0]] == 0 && recovered.actors[0].barriers == 2 &&
                recovered.mapVersion == placed.mapVersion + 1, "recovered state ABI");
            Require(Native.PollGameEvents(events, events.Length) == 2 && events[1].kind == 12 &&
                events[1].actor == 0 && events[1].value == placed.interactTiles[0], "recovery event ABI");
            Native.RequestStopGame();
            Require(Native.GetGameSnapshot(out _, bytes) == 0, "shutdown");
            Console.WriteLine("PASS C# P/Invoke: ABI, six workers, two inputs, coordinates, recovery and shutdown");
            return 0;
        }
        finally { Native.ShutdownGame(); }
    }
}
