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
        static readonly Color Flame = new Color(1f, 0.8f, 0.45f), Clods = new Color(0.34f, 0.25f, 0.17f, 0.9f), Black = new Color(0.13f, 0.12f, 0.12f, 0.95f);

        /// <summary>A machine's shot, from its gun's mouth. shot counts the shots it has fired.</summary>
        public void Gun(Weapon gun, Vector3 from, Vector3 to, int shot)
        {
            switch (gun)
            {
                case Weapon.Cannon:
                {
                    // Flame and smoke, an iron ball that can be followed, a small burst of fire and earth where it lands.
                    Muzzle(from, to, 0.4f, Flame);
                    Add(Kind.Shell, from, to, Color.white, ShellFlight, 0.2f);
                    to.y = WorldGround.Height(to.x, to.z);
                    Spark(to + Vector3.up * 0.3f, 0.8f, Fire, ShellFlight);
                    Puff(to, 0.8f, 5, Clods, ShellFlight);
                    Puff(to, 0.5f, 5, Palette.TimberDark, ShellFlight, true);
                    Scorch(to, 0.8f, ShellFlight);
                    if (!FigureStyle.Low) Fog(to + Vector3.up * 0.3f, 0.8f, 2, Black, ShellFlight + 0.05f);
                    break;
                }
                case Weapon.Gatling:
                    // A stream: a small flame and a tracer a shot, and a cloud now and then.
                    Add(Kind.Muzzle, from, from + (to - from).normalized * 0.45f, Flame, 0.09f, 0.18f);
                    Shot(from, to, Kind.Bullet, Flame);
                    if (shot % 6 == 0) Fog(from, 0.35f, 1, GunSmoke);
                    break;
                default:
                    Muzzle(from, to, 0.32f, Flame);
                    Shot(from, to, Kind.Bullet, Flame);
                    break;
            }
        }

        // The ball, dark against the ground, and a little smoke it draws after it.
        void DrawShell(in Fx f, float age, Vector3 right, Vector3 up)
        {
            for (int i = 1; i < 4 && age > i * 0.09f; i++)
                scorches.Billboard(Arc(f.From, f.To, age - i * 0.09f, ShellApex), right * f.Size, up * f.Size, new Color32(228, 218, 202, (byte)(120 - i * 28)));
            var ball = Arc(f.From, f.To, age, ShellApex);
            for (int i = 0; i < 2; i++) scorches.Billboard(ball, right * f.Size, up * f.Size, new Color32(26, 22, 20, 255)); // twice: a firmer edge
        }

        /// <summary>A machine breaks: planks and a dark cloud now, a thread of smoke over it for the time it lies there.</summary>
        public void Wreck(Vector3 at, float height)
        {
            Puff(at, 0.7f, 6, Palette.TimberDark, 0f, true);
            var top = at + Vector3.up * (height * 0.5f);
            Fog(top, 0.8f, 2, Black);
            for (int i = 1; i < 8; i++) Fog(top, 0.45f, 1, Black, i * 0.45f);
        }
    }
}
