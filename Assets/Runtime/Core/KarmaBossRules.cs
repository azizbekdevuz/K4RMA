using System;
namespace KarmaPrototype
{
    // Shared contact ledger: one hit per attack group, with an explicit GD02 parry contract.
    public sealed class KarmaAttackContact
    {
        public bool BreaksShieldOnParry { get; private set; }
        public bool ParryWithoutRiposte { get; }
        public bool HealOnParry { get; }
        public KarmaAttackContact(bool breaksShieldOnParry = false, bool parryWithoutRiposte = false, bool healOnParry = true)
        {
            BreaksShieldOnParry = breaksShieldOnParry;
            ParryWithoutRiposte = parryWithoutRiposte;
            HealOnParry = healOnParry;
        }
        public bool Consumed { get; private set; }
        public bool DealtDamage { get; private set; }
        public void RecordDamage() { DealtDamage = true; }
        public bool TryConsume() { if (Consumed) return false; Consumed = true; return true; }
    }
    public static class KarmaBossGeometry
    {
        // Continuous SAT: a translating oriented attack rectangle versus an
        // axis-aligned player rectangle. No diagonal enclosing-box false hits.
        public static bool SweptOrientedBox(float ax, float ay, float bx, float by,
            float px, float py, float ux, float uy, float length, float thickness,
            float playerHalfWidth, float playerHalfHeight)
            => SweptOrientedBox(ax, ay, bx, by, px, py, ux, uy, length, thickness, playerHalfWidth, playerHalfHeight, out _);

        public static bool SweptOrientedBox(float ax, float ay, float bx, float by,
            float px, float py, float ux, float uy, float length, float thickness,
            float playerHalfWidth, float playerHalfHeight, out float first)
        {
            first = 0;
            float last = 1;
            float dx = ax - px, dy = ay - py, vx = bx - ax, vy = by - ay;
            float hx = length / 2, hy = thickness / 2;
            return Axis(dx, vx, Math.Abs(ux) * hx + Math.Abs(uy) * hy + playerHalfWidth, ref first, ref last)
                && Axis(dy, vy, Math.Abs(uy) * hx + Math.Abs(ux) * hy + playerHalfHeight, ref first, ref last)
                && Axis(dx * ux + dy * uy, vx * ux + vy * uy,
                    hx + Math.Abs(ux) * playerHalfWidth + Math.Abs(uy) * playerHalfHeight, ref first, ref last)
                && Axis(-dx * uy + dy * ux, -vx * uy + vy * ux,
                    hy + Math.Abs(uy) * playerHalfWidth + Math.Abs(ux) * playerHalfHeight, ref first, ref last);
        }
        // Segment versus expanded AABB: exact swept rectangular attack, including target size.
        public static bool SweptBox(float ax, float ay, float bx, float by,
            float px, float py, float halfWidth, float halfHeight)
            => SweptBox(ax, ay, bx, by, px, py, halfWidth, halfHeight, out _);

        public static bool SweptBox(float ax, float ay, float bx, float by,
            float px, float py, float halfWidth, float halfHeight, out float first)
        {
            first = 0;
            float last = 1;
            return Axis(ax - px, bx - ax, halfWidth, ref first, ref last)
                && Axis(ay - py, by - ay, halfHeight, ref first, ref last);
        }
        static bool Axis(float origin, float delta, float extent, ref float first, ref float last)
        {
            if (Math.Abs(delta) < 0.000001f) return Math.Abs(origin) <= extent;
            float a = (-extent - origin) / delta, b = (extent - origin) / delta;
            first = Math.Max(first, Math.Min(a, b)); last = Math.Min(last, Math.Max(a, b));
            return first <= last;
        }
    }
}
