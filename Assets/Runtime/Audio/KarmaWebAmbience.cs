#if KARMA_WEB_MOTION_PACKS
using System.Runtime.InteropServices;

namespace KarmaPrototype
{
    // The large music beds use the browser's buffered media playback. Mixing and pause remain owned by KarmaAudio.
    internal static class KarmaWebAmbience
    {
        [DllImport("__Internal")] internal static extern void KarmaMusicPlay(string url, int loop, float volume, int held);
        [DllImport("__Internal")] internal static extern void KarmaMusicMix(float volume, int held);
        [DllImport("__Internal")] internal static extern int KarmaMusicActive();
        [DllImport("__Internal")] internal static extern void KarmaMusicStop();
    }
}
#endif
