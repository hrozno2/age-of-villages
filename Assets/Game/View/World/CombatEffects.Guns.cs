using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The guns of the war machines, and what is seen when one is destroyed: one short sign for each, so that a row of them
    /// firing stays easy to read.
    /// </summary>
    public sealed partial class CombatEffects
    {
        const float ShellFlight = 0.3f, ShellApex = 0.5f;
        static readonly Color Flame = new Color(1f, 0.8f, 0.45f);

        /// <summary>A machine's shot, from its gun's mouth. shot counts the shots it has fired.</summary>
        public void Gun(Weapon gun, Vector3 from, Vector3 to, int shot)
        {
            switch (gun)
            {
                case Weapon.Cannon:
                {
                    // Flame and smoke, an iron ball that can be followed, a small burst of fire and earth where it lands.
                    Muzzle(from, to, 0.5f, Flame);
                    Add(Kind.Shell, from, to, Color.white, ShellFlight, 0.13f);
                    to.y = WorldGround.Height(to.x, to.z);
                    Spark(to + Vector3.up * 0.25f, 0.55f, Fire, ShellFlight);
                    Puff(to, 0.8f, 6, Earth, ShellFlight);
                    Puff(to, 0.4f, 4, Palette.TimberDark, ShellFlight, true);
                    Scorch(to, 0.7f, ShellFlight);
                    if (!FigureStyle.Low) Fog(to + Vector3.up * 0.3f, 0.7f, 1, Soot, ShellFlight + 0.05f);
                    break;
                }
                case Weapon.Gatling:
                    // A stream: a small flame and a tracer a shot, and a cloud now and then.
                    Add(Kind.Muzzle, from, from + (to - from).normalized * 0.45f, Flame, 0.09f, 0.18f);
                    Shot(from, to, Kind.Bullet, Flame);
                    if (shot % 6 == 0) Fog(from, 0.35f, 1, GunSmoke);
                    break;
                default:
                    Muzzle(from, to, 0.42f, Flame);
                    Shot(from, to, Kind.Bullet, Flame);
                    break;
            }
        }

        // The ball, dark against the ground, and the thread of smoke it draws.
        void DrawShell(in Fx f, float age, Vector3 right, Vector3 up, Vector3 camPos)
        {
            var ball = Arc(f.From, f.To, age, ShellApex);
            lines.Line(Arc(f.From, f.To, Mathf.Max(0f, age - 0.3f), ShellApex), ball, 0.07f, new Color32(255, 236, 205, 110), camPos);
            for (int i = 0; i < 2; i++) scorches.Billboard(ball, right * f.Size, up * f.Size, new Color32(26, 22, 20, 255)); // twice: a firmer edge
        }

        /// <summary>A machine breaks: planks and a dark cloud now, a thread of smoke over it for the time it lies there.</summary>
        public void Wreck(Vector3 at, float height)
        {
            Puff(at, 0.7f, 6, Palette.TimberDark, 0f, true);
            Puff(at, 0.8f, 5, Earth, 0.3f);
            var top = at + Vector3.up * (height * 0.4f);
            Fog(top, 0.7f, 2, Soot);
            for (int i = 1; i < 5; i++) Fog(top, 0.4f, 1, Soot, i * 0.8f);
        }
    }
}
