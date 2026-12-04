using UnityEngine;

namespace KarmaPrototype
{
    public sealed partial class KarmaSwordWaveAnimation
    {
        // Endpoints are measured on the displayed 96-unit cell, before sprite and parent mirroring.
        // Sample the steel at the heel, curve and tip of each articulated combat pose.
        // The restored volley drawings have different curved blades from the general combat sheets.
        // Coordinates follow the middle of the steel at the guard, midpoint and tip, in a 96-unit cell.
        static readonly System.Collections.Generic.Dictionary<string, (Vector2 heel, Vector2 bend, Vector2 tip)> volleyBlades = new()
        {
            ["Wave/SW01_00"] = (new(41.090f, 21.643f), new(23.054f, 15.838f), new(4.469f, 11.028f)),
            ["Wave/SW01_01"] = (new(53.875f, 33.654f), new(72.496f, 34.041f), new(91.467f, 33.302f)),
            ["Wave/SW01_02"] = (new(54.911f, 36.302f), new(73.423f, 38.850f), new(92.367f, 40.316f)),
            ["Wave/SW01_03"] = (new(53.100f, 40.089f), new(71.585f, 42.927f), new(90.512f, 44.691f)),
            ["Wave/Windup_00"] = (new(57.81595f, 56.97406f), new(75.73190f, 64.08318f), new(93.72184f, 70.89409f)),
            ["Wave/FollowThrough_00"] = (new(58.41595f, 57.53656f), new(76.33190f, 64.64568f), new(94.32184f, 71.45659f)),
            ["WaveRise/SW01_00"] = (new(40.458f, 22.390f), new(24.460f, 16.891f), new(8.297f, 12.485f)),
            ["WaveRise/SW01_01"] = (new(61.468f, 37.670f), new(77.991f, 38.063f), new(94.482f, 37.342f)),
            ["WaveRise/SW01_02"] = (new(59.722f, 39.837f), new(76.146f, 42.267f), new(92.616f, 43.583f)),
            ["WaveRise/SW01_03"] = (new(57.803f, 42.723f), new(74.203f, 45.426f), new(90.659f, 47.017f)),
            ["WaveRise/Windup_00"] = (new(51.6423f, 57.0387f), new(67.3046f, 63.8864f), new(83.2357f, 69.7653f)),
            ["WaveRise/FollowThrough_00"] = (new(51.3184f, 56.1326f), new(66.9807f, 62.9803f), new(82.9118f, 68.8592f)),
            ["WaveWard/SW01_00"] = (new(40.0340f, 22.3900f), new(24.2374f, 16.9026f), new(8.2502f, 12.6005f)),
            ["WaveWard/SW01_01"] = (new(54.9740f, 34.2950f), new(71.2986f, 34.7387f), new(87.6004f, 33.9707f)),
            ["WaveWard/SW01_02"] = (new(55.9100f, 36.8370f), new(72.1330f, 39.2928f), new(88.4180f, 40.5393f)),
            ["WaveWard/SW01_03"] = (new(54.4150f, 40.2850f), new(70.6135f, 43.0109f), new(86.8855f, 44.5287f)),
            ["WaveWard/Windup_00"] = (new(49.7754f, 55.8159f), new(65.6358f, 61.3033f), new(81.6424f, 65.1166f)),
            ["WaveWard/FollowThrough_00"] = (new(48.7457f, 55.8473f), new(64.6060f, 61.3347f), new(80.6126f, 65.1480f)),
            ["WaveFinal/SW01_00"] = (new(40.458f, 22.390f), new(24.533f, 16.866f), new(8.418f, 12.522f)),
            ["WaveFinal/SW01_01"] = (new(60.339f, 36.170f), new(76.795f, 36.610f), new(93.228f, 35.843f)),
            ["WaveFinal/SW01_02"] = (new(58.875f, 38.337f), new(75.229f, 40.805f), new(91.645f, 42.069f)),
            ["WaveFinal/SW01_03"] = (new(56.815f, 41.223f), new(73.145f, 43.963f), new(89.547f, 45.501f)),
            ["WaveFinal/Windup_00"] = (new(46.97279f, 54.67762f), new(62.54311f, 61.71645f), new(78.29140f, 68.01824f)),
            ["WaveFinal/FollowThrough_00"] = (new(47.53750f, 55.61512f), new(63.10781f, 62.65395f), new(78.85611f, 68.95574f)),
        };
        static readonly System.Collections.Generic.Dictionary<string, (Vector2 heel, Vector2 bend, Vector2 tip)> combatBlades = new()
        {
            // Painted SW05 blade in the same 96-unit cell space as the other combat sockets.
            // Standing grips can be sampled on the first tick of a charge.
            ["Wave/Idle"] = (new(30.24463f, 59.77359f), new(54.74555f, 68.77192f), new(79.34766f, 77.39279f)),
            ["WaveWard/Idle"] = (new(29.8565f, 57.4928f), new(57.1866f, 64.6124f), new(84.7687f, 69.5600f)),
            ["WaveRise/Idle"] = (new(45.2912f, 58.2654f), new(68.5508f, 66.8673f), new(92.2096f, 74.2522f)),
            ["WaveFinal/Idle"] = (new(43.73413f, 57.84510f), new(67.29477f, 66.98400f), new(91.12471f, 75.16596f)),
            ["WaveFinal/SwordRain_01"] = (new(35.97f, 55.87f), new(20.33f, 69.63f), new(3.77f, 82.75f)),
            ["WaveFinal/SwordRain_02"] = (new(41.99f, 53.51f), new(21.51f, 57.36f), new(0.57f, 60.17f)),
            ["WaveFinal/SwordRain_03"] = (new(42.68f, 22.27f), new(61.91f, 14.26f), new(81.81f, 7.17f)),
            ["WaveFinal/SwordRain_04"] = (new(44.06f, 19.41f), new(62.49f, 9.71f), new(81.68f, 0.86f)),
            ["WaveFinal/SwordRain_05"] = (new(38.27414f, 51.07541f), new(58.24428f, 57.48294f), new(78.21442f, 63.89047f)),
            ["WaveFinal/SwordRain_06"] = (new(43.59946f, 17.91253f), new(22.63464f, 18.49488f), new(1.66981f, 19.07724f)),
            ["WaveFinal/SwordRain_07"] = (new(48.51282f, 30.31731f), new(69.47906f, 29.78843f), new(90.44530f, 29.25955f)),
            ["WaveFinal/SwordRain_08"] = (new(51.94444f, 46.38983f), new(69.20773f, 58.29956f), new(86.47102f, 70.20929f)),
            ["WaveFinal/SwordRain_09"] = (new(52.19381f, 46.98453f), new(69.73258f, 58.48473f), new(87.27134f, 69.98493f)),
            ["WaveFinal/SwordRain_10"] = (new(41.09483f, 37.78125f), new(59.42505f, 27.58979f), new(77.75527f, 17.39833f)),
            ["WaveFinal/SwordRain_14"] = (new(59.51349f, 46.91923f), new(76.69966f, 58.93998f), new(93.88583f, 70.96074f)),
            ["WaveFinal/SwordRain_15"] = (new(34.07f, 50.46f), new(17.48f, 63.07f), new(1.35f, 76.71f)),
            ["WaveFinal/SwordRain_16"] = (new(44.34f, 55.33f), new(63.63f, 62.71f), new(84.28f, 68.13f)),
            ["Wave/FollowThrough_00"] = (new(63.875f, 60.375f), new(73.125f, 69.000f), new(81.500f, 78.000f)),
            ["Wave/FollowThrough_01"] = (new(56.750f, 63.375f), new(62.125f, 74.750f), new(66.500f, 86.250f)),
            ["Wave/FollowThrough_02"] = (new(42.375f, 68.250f), new(34.500f, 78.625f), new(26.125f, 88.125f)),
            ["Wave/Guard_00"] = (new(46.625f, 46.875f), new(56.375f, 37.875f), new(66.625f, 29.875f)),
            ["Wave/Guard_01"] = (new(43.125f, 46.375f), new(51.000f, 35.375f), new(59.500f, 25.250f)),
            ["Wave/Guard_02"] = (new(40.500f, 46.375f), new(44.750f, 34.250f), new(49.875f, 22.875f)),
            ["Wave/SW01_00"] = (new(26.625f, 37.750f), new(17.375f, 39.875f), new(8.250f, 41.375f)),
            ["Wave/SW01_01"] = (new(46.875f, 44.500f), new(56.750f, 43.500f), new(66.375f, 43.125f)),
            ["Wave/SW01_02"] = (new(48.125f, 48.125f), new(57.375f, 48.250f), new(66.500f, 49.125f)),
            ["Wave/SW01_03"] = (new(45.125f, 55.250f), new(53.500f, 59.625f), new(61.375f, 64.500f)),
            ["Wave/SW02_00"] = (new(46.125f, 51.214f), new(52.125f, 43.714f), new(58.406f, 37.071f)),
            ["Wave/SW02_01"] = (new(45.750f, 51.964f), new(53.719f, 48.107f), new(61.688f, 45.000f)),
            ["Wave/SW02_02"] = (new(47.531f, 52.714f), new(55.969f, 51.536f), new(64.312f, 51.000f)),
            ["Wave/SW02_03"] = (new(54.094f, 50.357f), new(62.625f, 49.500f), new(70.969f, 49.393f)),
            ["Wave/SW02_04"] = (new(52.406f, 55.071f), new(60.562f, 56.571f), new(68.344f, 58.607f)),
            ["Wave/SW02_05"] = (new(46.875f, 59.786f), new(53.062f, 66.536f), new(58.594f, 73.607f)),
            ["Wave/SWBasic_00"] = (new(38.906f, 26.424f), new(44.623f, 16.494f), new(48.663f, 6.023f)),
            ["Wave/SWBasic_01"] = (new(48.641f, 49.016f), new(59.711f, 48.005f), new(70.537f, 47.016f)),
            ["Wave/SWBasic_02"] = (new(46.382f, 59.195f), new(56.482f, 63.460f), new(66.359f, 67.631f)),
            ["Wave/SWBasicRanged_00"] = (new(41.156f, 37.625f), new(38.625f, 31.125f), new(36.469f, 24.375f)),
            ["Wave/SWBasicRanged_01"] = (new(48.656f, 48.375f), new(54.188f, 50.375f), new(59.438f, 53.000f)),
            ["Wave/SWBasicRanged_02"] = (new(45.938f, 55.250f), new(49.219f, 61.625f), new(52.031f, 68.250f)),
            ["Wave/Windup_00"] = (new(39.625f, 68.000f), new(32.250f, 77.750f), new(24.250f, 86.750f)),
            ["Wave/Windup_01"] = (new(54.125f, 48.875f), new(63.125f, 40.625f), new(72.625f, 33.250f)),
            ["Wave/Windup_02"] = (new(61.875f, 32.250f), new(69.500f, 22.375f), new(77.625f, 13.375f)),
            ["WaveFinal/FollowThrough_00"] = (new(51.360f, 61.250f), new(60.000f, 70.125f), new(67.920f, 79.375f)),
            ["WaveFinal/FollowThrough_01"] = (new(45.000f, 65.125f), new(49.560f, 76.250f), new(53.400f, 87.375f)),
            ["WaveFinal/FollowThrough_02"] = (new(29.160f, 69.375f), new(20.760f, 77.250f), new(12.120f, 84.500f)),
            ["WaveFinal/Guard_00"] = (new(50.250f, 50.125f), new(59.625f, 42.250f), new(69.250f, 35.000f)),
            ["WaveFinal/Guard_01"] = (new(47.250f, 51.000f), new(54.750f, 41.375f), new(62.500f, 32.500f)),
            ["WaveFinal/Guard_02"] = (new(44.750f, 49.750f), new(49.125f, 38.625f), new(54.125f, 28.125f)),
            ["WaveFinal/SW01_00"] = (new(26.875f, 40.000f), new(16.375f, 42.000f), new(6.000f, 43.500f)),
            ["WaveFinal/SW01_01"] = (new(40.875f, 38.250f), new(49.375f, 31.375f), new(58.250f, 25.375f)),
            ["WaveFinal/SW01_02"] = (new(47.375f, 49.125f), new(57.625f, 48.375f), new(67.750f, 48.250f)),
            ["WaveFinal/SW01_03"] = (new(46.750f, 57.375f), new(56.000f, 62.625f), new(64.750f, 68.375f)),
            ["WaveFinal/SW02_00"] = (new(44.719f, 58.714f), new(50.250f, 52.393f), new(55.969f, 46.500f)),
            ["WaveFinal/SW02_01"] = (new(44.531f, 58.179f), new(52.031f, 54.857f), new(59.531f, 52.071f)),
            ["WaveFinal/SW02_02"] = (new(46.125f, 58.714f), new(54.000f, 57.857f), new(61.781f, 57.643f)),
            ["WaveFinal/SW02_03"] = (new(51.656f, 57.857f), new(59.250f, 57.321f), new(66.656f, 57.429f)),
            ["WaveFinal/SW02_04"] = (new(50.719f, 60.000f), new(58.500f, 61.607f), new(65.906f, 63.857f)),
            ["WaveFinal/SW02_05"] = (new(45.844f, 64.821f), new(51.375f, 71.357f), new(56.438f, 78.107f)),
            ["WaveFinal/SW03_00"] = (new(55.375f, 52.375f), new(56.375f, 63.125f), new(56.750f, 73.875f)),
            ["WaveFinal/SW03_01"] = (new(53.500f, 47.375f), new(55.125f, 58.000f), new(56.000f, 68.375f)),
            ["WaveFinal/SW03_02"] = (new(56.125f, 54.125f), new(57.875f, 64.625f), new(58.875f, 75.000f)),
            ["WaveFinal/SW03_03"] = (new(57.875f, 61.000f), new(61.750f, 71.375f), new(64.875f, 81.875f)),
            ["WaveFinal/SW04_00"] = (new(45.125f, 49.625f), new(52.375f, 40.250f), new(60.000f, 31.625f)),
            ["WaveFinal/SW04_01"] = (new(42.625f, 48.375f), new(47.000f, 37.625f), new(51.875f, 27.250f)),
            ["WaveFinal/SW04_02"] = (new(55.875f, 49.125f), new(66.250f, 45.125f), new(76.750f, 41.750f)),
            ["WaveFinal/SW04_03"] = (new(59.625f, 48.500f), new(70.625f, 46.375f), new(81.375f, 45.000f)),
            ["WaveFinal/SW05_00"] = (new(51.750f, 42.000f), new(61.375f, 35.250f), new(71.250f, 29.125f)),
            ["WaveFinal/SW05_01"] = (new(41.000f, 35.250f), new(31.875f, 28.125f), new(23.250f, 20.625f)),
            ["WaveFinal/SW05_02"] = (new(55.250f, 45.125f), new(66.000f, 43.250f), new(76.625f, 42.250f)),
            ["WaveFinal/SW05_03"] = (new(55.500f, 65.625f), new(60.500f, 75.625f), new(64.750f, 85.750f)),
            ["WaveFinal/SWBasic_00"] = (new(46.270f, 36.800f), new(49.885f, 27.900f), new(52.348f, 18.545f)),
            ["WaveFinal/SWBasic_01"] = (new(53.170f, 55.919f), new(60.631f, 54.893f), new(67.928f, 53.891f)),
            ["WaveFinal/SWBasic_02"] = (new(51.914f, 63.723f), new(59.197f, 68.119f), new(66.319f, 72.419f)),
            ["WaveFinal/SWBasicRanged_00"] = (new(41.156f, 42.125f), new(38.156f, 33.750f), new(35.625f, 25.375f)),
            ["WaveFinal/SWBasicRanged_01"] = (new(50.344f, 53.250f), new(57.469f, 56.250f), new(64.125f, 59.750f)),
            ["WaveFinal/SWBasicRanged_02"] = (new(47.438f, 60.375f), new(51.750f, 69.375f), new(55.500f, 78.625f)),
            ["WaveFinal/Windup_00"] = (new(38.250f, 69.250f), new(28.875f, 77.625f), new(19.375f, 85.250f)),
            ["WaveFinal/Windup_01"] = (new(56.125f, 51.875f), new(65.750f, 43.750f), new(75.625f, 36.375f)),
            ["WaveFinal/Windup_02"] = (new(63.875f, 32.375f), new(72.625f, 21.750f), new(81.875f, 12.000f)),
            ["WaveRise/FollowThrough_00"] = (new(55.375f, 58.250f), new(65.125f, 67.125f), new(74.125f, 76.375f)),
            ["WaveRise/FollowThrough_01"] = (new(49.250f, 62.375f), new(54.625f, 73.375f), new(59.000f, 84.375f)),
            ["WaveRise/FollowThrough_02"] = (new(33.875f, 65.500f), new(24.000f, 73.000f), new(14.000f, 79.750f)),
            ["WaveRise/Guard_00"] = (new(47.000f, 51.250f), new(57.375f, 41.750f), new(68.125f, 33.000f)),
            ["WaveRise/Guard_01"] = (new(44.000f, 51.125f), new(52.250f, 39.250f), new(61.000f, 28.625f)),
            ["WaveRise/Guard_02"] = (new(41.500f, 51.125f), new(45.875f, 38.250f), new(51.125f, 26.125f)),
            ["WaveRise/SW01_00"] = (new(29.750f, 38.625f), new(17.250f, 41.750f), new(4.875f, 43.875f)),
            ["WaveRise/SW01_01"] = (new(49.750f, 52.000f), new(60.500f, 50.625f), new(71.125f, 50.125f)),
            ["WaveRise/SW01_02"] = (new(52.500f, 51.125f), new(64.375f, 51.125f), new(75.875f, 51.875f)),
            ["WaveRise/SW01_03"] = (new(49.625f, 58.625f), new(60.125f, 64.000f), new(70.125f, 70.000f)),
            ["WaveRise/SW02_00"] = (new(46.219f, 63.643f), new(51.188f, 57.214f), new(56.344f, 51.643f)),
            ["WaveRise/SW02_01"] = (new(46.219f, 62.143f), new(53.438f, 58.500f), new(60.656f, 55.500f)),
            ["WaveRise/SW02_02"] = (new(47.344f, 63.214f), new(54.844f, 61.929f), new(62.156f, 61.393f)),
            ["WaveRise/SW02_03"] = (new(52.500f, 60.643f), new(60.281f, 59.571f), new(67.969f, 59.464f)),
            ["WaveRise/SW02_04"] = (new(51.375f, 63.750f), new(58.969f, 64.929f), new(66.188f, 66.750f)),
            ["WaveRise/SW02_05"] = (new(47.156f, 67.929f), new(52.781f, 73.821f), new(57.938f, 80.250f)),
            ["WaveRise/SW03_00"] = (new(50.000f, 54.125f), new(51.625f, 65.750f), new(52.375f, 77.125f)),
            ["WaveRise/SW03_01"] = (new(48.500f, 48.625f), new(50.750f, 60.125f), new(52.125f, 71.500f)),
            ["WaveRise/SW03_02"] = (new(50.625f, 56.250f), new(52.875f, 67.250f), new(54.375f, 78.000f)),
            ["WaveRise/SW03_03"] = (new(52.125f, 60.000f), new(56.625f, 70.375f), new(60.125f, 80.875f)),
            ["WaveRise/SWBasic_00"] = (new(47.183f, 36.547f), new(51.142f, 27.240f), new(53.954f, 17.453f)),
            ["WaveRise/SWBasic_01"] = (new(54.478f, 55.240f), new(61.973f, 54.440f), new(69.302f, 53.659f)),
            ["WaveRise/SWBasic_02"] = (new(52.225f, 62.569f), new(58.992f, 66.580f), new(65.610f, 70.501f)),
            ["WaveRise/SWBasicRanged_00"] = (new(40.250f, 38.875f), new(35.000f, 28.750f), new(30.625f, 19.000f)),
            ["WaveRise/SWBasicRanged_01"] = (new(54.500f, 47.875f), new(67.000f, 51.250f), new(79.000f, 55.375f)),
            ["WaveRise/SWBasicRanged_02"] = (new(47.875f, 61.750f), new(53.875f, 70.250f), new(59.125f, 79.250f)),
            ["WaveRise/Windup_00"] = (new(42.125f, 68.500f), new(31.375f, 76.750f), new(20.500f, 84.000f)),
            ["WaveRise/Windup_01"] = (new(59.000f, 52.625f), new(68.750f, 43.500f), new(79.000f, 35.250f)),
            ["WaveRise/Windup_02"] = (new(65.500f, 40.625f), new(73.250f, 30.125f), new(81.750f, 20.625f)),
            ["WaveWard/FollowThrough_00"] = (new(62.250f, 59.625f), new(70.500f, 66.875f), new(77.750f, 74.750f)),
            ["WaveWard/FollowThrough_01"] = (new(55.250f, 62.000f), new(60.375f, 72.000f), new(64.125f, 82.125f)),
            ["WaveWard/FollowThrough_02"] = (new(40.250f, 67.500f), new(33.000f, 76.125f), new(25.125f, 83.500f)),
            ["WaveWard/Guard_00"] = (new(47.000f, 49.125f), new(55.500f, 40.625f), new(64.750f, 33.750f)),
            ["WaveWard/Guard_01"] = (new(44.000f, 50.750f), new(50.375f, 41.250f), new(57.625f, 32.875f)),
            ["WaveWard/Guard_02"] = (new(41.375f, 49.500f), new(44.875f, 38.750f), new(49.375f, 28.875f)),
            ["WaveWard/SW01_00"] = (new(25.375f, 38.375f), new(16.125f, 40.875f), new(6.875f, 42.250f)),
            ["WaveWard/SW01_01"] = (new(39.500f, 37.875f), new(46.625f, 31.250f), new(54.500f, 25.750f)),
            ["WaveWard/SW01_02"] = (new(46.625f, 47.875f), new(56.125f, 46.500f), new(65.375f, 46.250f)),
            ["WaveWard/SW01_03"] = (new(44.750f, 59.250f), new(52.875f, 63.250f), new(60.375f, 68.000f)),
            ["WaveWard/SW02_00"] = (new(45.094f, 54.429f), new(50.156f, 47.571f), new(55.781f, 41.893f)),
            ["WaveWard/SW02_01"] = (new(44.719f, 54.321f), new(51.750f, 50.571f), new(58.969f, 47.786f)),
            ["WaveWard/SW02_02"] = (new(46.406f, 54.964f), new(54.000f, 53.571f), new(61.406f, 53.250f)),
            ["WaveWard/SW02_03"] = (new(52.781f, 53.679f), new(60.094f, 52.393f), new(67.312f, 52.500f)),
            ["WaveWard/SW02_04"] = (new(51.281f, 57.429f), new(58.594f, 58.286f), new(65.438f, 60.321f)),
            ["WaveWard/SW02_05"] = (new(45.656f, 62.250f), new(51.375f, 67.821f), new(56.156f, 74.250f)),
            ["WaveWard/SW04_00"] = (new(38.250f, 42.125f), new(45.500f, 31.250f), new(53.750f, 21.750f)),
            ["WaveWard/SW04_01"] = (new(35.625f, 41.750f), new(39.375f, 29.875f), new(44.375f, 19.125f)),
            ["WaveWard/SW04_02"] = (new(51.875f, 42.250f), new(62.750f, 37.250f), new(73.750f, 33.500f)),
            ["WaveWard/SW04_03"] = (new(56.875f, 40.375f), new(68.625f, 36.875f), new(80.375f, 35.375f)),
            ["WaveWard/SWBasic_00"] = (new(44.903f, 37.158f), new(48.232f, 29.194f), new(50.416f, 20.751f)),
            ["WaveWard/SWBasic_01"] = (new(51.577f, 55.104f), new(58.267f, 54.199f), new(64.810f, 53.315f)),
            ["WaveWard/SWBasic_02"] = (new(48.779f, 63.488f), new(54.527f, 67.115f), new(60.149f, 70.662f)),
            ["WaveWard/SWBasicRanged_00"] = (new(39.500f, 37.250f), new(34.500f, 28.250f), new(30.750f, 19.250f)),
            ["WaveWard/SWBasicRanged_01"] = (new(53.750f, 53.875f), new(63.875f, 56.500f), new(73.500f, 60.000f)),
            ["WaveWard/SWBasicRanged_02"] = (new(47.875f, 65.875f), new(53.750f, 74.000f), new(58.500f, 82.375f)),
            ["WaveWard/Windup_00"] = (new(37.000f, 69.250f), new(29.500f, 78.125f), new(21.250f, 85.875f)),
            ["WaveWard/Windup_01"] = (new(53.500f, 48.750f), new(62.125f, 40.500f), new(71.375f, 33.375f)),
            ["WaveWard/Windup_02"] = (new(61.625f, 35.000f), new(68.250f, 25.875f), new(75.625f, 17.750f)),
        };
        static System.Collections.Generic.Dictionary<string, Vector4> chargeBladeSockets;
        static bool TryBladeEndpoints(string key, out Vector4 endpoints)
        {
            if (chargeBladeSockets == null)
            {
                chargeBladeSockets = new System.Collections.Generic.Dictionary<string, Vector4>();
                foreach (var line in Resources.Load<TextAsset>("Motions12/BladeSockets").text.Split(new[] {'\n'}, System.StringSplitOptions.RemoveEmptyEntries))
                {
                    var f = line.Split('\t');
                    chargeBladeSockets.Add(f[0], new Vector4(int.Parse(f[1]), int.Parse(f[2]), int.Parse(f[3]), int.Parse(f[4])));
                }
            }
            return chargeBladeSockets.TryGetValue(key, out endpoints);
        }
        static Vector2 ChargeBladePoint(SpriteRenderer renderer, Vector2 socket)
        {
            var sprite = renderer.sprite;
            var pixel = new Vector2(socket.x / 96 * sprite.rect.width, (1 - socket.y / 96) * sprite.rect.height);
            Vector2 local = (pixel - sprite.pivot) / sprite.pixelsPerUnit;
            if (renderer.flipX) local.x = -local.x;
            if (renderer.flipY) local.y = -local.y;
            return renderer.transform.TransformPoint(local);
        }

        internal static bool BladePoints(SpriteRenderer renderer, out Vector2 heel, out Vector2 bend, out Vector2 tip)
        {
            heel = bend = tip = default;
            if (renderer == null || renderer.sprite == null) return false;
            var sprite = renderer.sprite;
            var animator = renderer.GetComponentInParent<KarmaCharacterAnimator>();
            if (animator == null) return false;
            if (animator.SwordCarryPoints(renderer, out heel, out bend, out tip)) return true;
            if (animator.SwordGroundBladePoints(out heel, out bend, out tip)) return true;
            if (animator.SwordBasicBladePoints(out heel, out bend, out tip)) return true;
            if (animator.SwordCastBladePoints(out heel, out bend, out tip)) return true;
            if (animator.SwordShieldBladePoints(renderer, out heel, out bend, out tip)) return true;
            string key = animator.MotionForm + "/" + sprite.name;
            var drawings = animator.UsesVolleyBladeSockets(sprite) ? volleyBlades : combatBlades;
            if (drawings.TryGetValue(key, out var cut))
            {
                heel = ChargeBladePoint(renderer, cut.heel);
                tip = ChargeBladePoint(renderer, cut.tip);
                bend = Vector2.Lerp(heel, tip, 0.5f);
                return true;
            }
            if (!TryBladeEndpoints(key, out var ends)) return false;
            heel = ChargeBladePoint(renderer, new Vector2(ends.x, ends.y));
            tip = ChargeBladePoint(renderer, new Vector2(ends.z, ends.w));
            bend = Vector2.Lerp(heel, tip, 0.5f);
            return true;
        }
    }
}
