using UnityEngine;

namespace KarmaPrototype
{
    public sealed partial class KarmaGuardDome
    {
        public void Dissolve()
        {
            dissolving = true; dissolveAge = 0; roof.enabled = false;
            if (!exploding && !warning && releaseMotes == null) BuildRelease();
            Paint();
        }
        void BuildRelease()
        {
            // Decorative geometry only: owned by the dome and its existing 0.4 second lifetime.
            releaseMotes = new LineRenderer[48];
            for (int i = 0; i < releaseMotes.Length; i++)
            {
                float size = Radius * (0.004f + (i % 3) * 0.001f);
                releaseMotes[i] = Line("Success gold mote", transform,
                    new[] { Vector2.up * size, Vector2.right * size * 0.45f,
                        Vector2.down * size, Vector2.left * size * 0.45f, Vector2.up * size },
                    size * 0.55f, 14);
            }
            releaseThreads = new LineRenderer[9];
            for (int i = 0; i < releaseThreads.Length; i++)
                releaseThreads[i] = Line("Success unravelling light", transform, new Vector2[12], Radius * 0.0025f, 14);
        }
        float ReleaseAt(float angle, float progress)
        {
            float fromTop = Mathf.Abs(angle - Mathf.PI * 0.5f) / (Mathf.PI * 0.5f);
            return Mathf.Clamp01((progress - 0.12f - fromTop * 0.35f) / 0.35f);
        }
        void PaintRelease()
        {
            float t = Mathf.Clamp01(dissolveAge / 0.4f);
            var light = new Color(1, 0.92f, 0.68f);
            float flash = Mathf.Sin(Mathf.Clamp01(t / 0.35f) * Mathf.PI);
            fill.color = new Color(1, 0.85f, 0.55f, (0.035f + flash * 0.025f) * (1 - t));
            PaintRim(1, 0, true);
            light.a = (0.5f + flash * 0.4f) * (1 - t);
            floor.startColor = floor.endColor = light;
            for (int i = 0; i < ornaments.Length; i++)
            {
                float gone = i < 7 ? ReleaseAt(Mathf.PI * (i + 1) / 8, t) : t;
                ornaments[i].color = new Color(1 + flash * 0.65f, 1 + flash * 0.55f, 1 + flash * 0.35f, 1 - gone);
            }
            for (int i = 0; i < releaseMotes.Length; i++)
            {
                float angle = Mathf.PI * (i + 0.5f) / releaseMotes.Length;
                float life = ReleaseAt(angle, t);
                var home = Arc(angle, Radius * (i % 3 == 0 ? 0.985f : 1));
                var drift = new Vector2(Mathf.Sin(i * 2.4f + life * 3) * 0.012f, life * 0.09f) * Radius;
                releaseMotes[i].transform.localPosition = home + drift;
                light.a = Mathf.Sin(life * Mathf.PI) * (1 - t) * 1.6f;
                releaseMotes[i].startColor = releaseMotes[i].endColor = light;
            }
            for (int i = 0; i < releaseThreads.Length; i++)
            {
                float angle = Mathf.PI * (i + 1) / 10;
                float life = ReleaseAt(angle, t);
                Vector2 home = Arc(angle, Radius);
                var line = releaseThreads[i];
                for (int j = 0; j < line.positionCount; j++)
                {
                    float u = j / (float)(line.positionCount - 1);
                    line.SetPosition(j, home + new Vector2(Mathf.Sin(u * 5 + i) * life * 0.024f,
                        u * life * 0.1f + life * 0.025f) * Radius);
                }
                light.a = Mathf.Sin(life * Mathf.PI) * (1 - t) * 0.8f;
                line.startColor = light; light.a = 0; line.endColor = light;
            }
        }
    }
}
