using System;
using UnityEngine;

namespace KarmaPrototype
{
    // Pixel measurements on the original Wave drawings. The importer and the
    // animation use the same crossguard so the rigid combat steel starts at the hand.
    public static class KarmaSwordGrowthSteel
    {
        public readonly struct Mount
        {
            public readonly Vector2 Grip, Middle, Point;
            public readonly Vector2? Pommel;
            public readonly float HalfWidth;
            public Mount(float x, float y, float mx, float my, float tx, float ty, float halfWidth, Vector2? pommel = null)
            { Grip = new(x, y); Middle = new(mx, my); Point = new(tx, ty); HalfWidth = halfWidth; Pommel = pommel; }
        }

        static readonly Mount[] guard = {
            new(249,405,135,481,16,547,9,new Vector2(308,373)), new(352,323,437,216,509,100,9,new Vector2(295,383)),
            new(343,288,334,151,307,17,9,new Vector2(338,368))
        };
        static readonly Mount[] rise = {
            new(208,396,329,445,455,491,8), new(217,411,333,470,454,528,8),
            new(217,434,338,482,464,528,8), new(213,463,339,496,469,528,8),
            new(220,430,347,456,479,480,8), new(229,395,358,415,490,432,8),
            new(229,371,359,362,492,349,8), new(225,335,350,297,478,255,8),
            new(238,288,361,235,481,170,8), new(230,244,328,156,426,64,8),
            new(247,202,337,106,425,6,8), new(246,219,339,126,432,30,8)
        };
        static readonly Mount[] stumble = {
            new(309,464,216,581,113,697,13,new Vector2(384,390)), new(276,410,157,504,31,600,13,new Vector2(360,367)),
            new(293,455,192,565,85,678,13,new Vector2(369,395))
        };
        static readonly Mount[] fall = {
            new(270,462,174,588,65,708,13,new Vector2(346,383)), new(246,482,139,597,19,707,13,new Vector2(330,417)),
            new(290,594,164,653,30,702,13,new Vector2(406,561))
        };

        public static bool TryMount(string pose, out Mount mount, out Vector2 cell)
        {
            mount = default;
            cell = default;
            if (pose == "InspectWeapon")
            {
                cell = new(1180,1333); mount = new(553,541,817,543,1083,520,21); return true;
            }
            Mount[] frames;
            int index;
            if (pose.StartsWith("GuardImitation_", System.StringComparison.Ordinal))
            {
                frames = guard; cell = new(672,672);
                index = pose switch { "GuardImitation_Observe" => 0, "GuardImitation_Raise" => 1, "GuardImitation_Upright" => 2, _ => -1 };
            }
            else
            {
                if (pose.StartsWith("RiseImitation_", System.StringComparison.Ordinal)) { frames = rise; cell = new(512,576); }
                else if (pose.StartsWith("GrowthStumble_", System.StringComparison.Ordinal)) { frames = stumble; cell = new(800,768); }
                else if (pose.StartsWith("GrowthFalter_", System.StringComparison.Ordinal)) { frames = fall; cell = new(768,768); }
                else return false;
                if (!int.TryParse(pose.AsSpan(pose.Length - 2), out index)) return false;
            }
            if ((uint)index >= frames.Length) return false;
            mount = frames[index];
            return true;
        }
    }
}
