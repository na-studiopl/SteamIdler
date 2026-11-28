using System.Runtime.InteropServices;

namespace SteamIdler;

static class SleepBlocker
{
    private const uint Continuous = 0x80000000;
    private const uint SystemRequired = 0x00000001;

    [DllImport("kernel32.dll")]
    private static extern uint SetThreadExecutionState(uint flags);

    // Stops Windows going to sleep by itself; the screen may still turn off. The request belongs
    // to the calling thread, so always call this from the window's thread.
    public static void Set(bool keepAwake) =>
        SetThreadExecutionState(keepAwake ? Continuous | SystemRequired : Continuous);
}
