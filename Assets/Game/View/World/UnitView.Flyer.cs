using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// How the Tombstone Flyer moves. Its limbs are named in PlaceholderModels.Flyer.cs: the front legs are the wings, the
    /// left leg the tail, upper the neck and head the lower jaw. On Low the wings are flaps and <see cref="Simple"/> beats them.
    /// </summary>
    public sealed partial class UnitView
    {
        const float CrashTime = 0.55f;

        void Flight(float now, float walk)
        {
            float h = Parts.Height, beat = now * 4.2f + seed, s = Mathf.Sin(beat);
            // On its way it beats its wings twice and glides, over and over; above its camp and in a fight it never glides.
            float round = Mathf.Repeat(now * 0.36f + seed, 1f);
            float glide = walk * (1f - aim) * Mathf.SmoothStep(0f, 1f, (round - 0.5f) / 0.12f) * Mathf.SmoothStep(0f, 1f, (1f - round) / 0.1f);
            // A strike: the neck rears back and the jaws open, then it stoops on its prey and snaps.
            float since = now - attackAt, hit = Kick(now - hitAt, 0.04f, 8f);
            float snap = since >= 0f && since < 0.45f ? Mathf.Sin(since / 0.45f * Mathf.PI) : 0f;
            float rear = nextAttackAt > 0f && aim > 0.5f ? (1f - Mathf.Clamp01((nextAttackAt - now) / 0.5f)) * (1f - snap) : 0f;

            float pitch = Mathf.Lerp(-9f, 7f, walk) - 8f * rear + 20f * snap - 8f * hit;
            float roll = Mathf.Clamp(yawVel * -0.12f, -26f, 26f) * walk + (Stunned ? Mathf.Sin(now * 7f) * 9f : 0f);
            Parts.Body.localPosition = new Vector3(0f, -0.05f * s * (1f - glide) - 0.1f * aim - 0.1f * snap, 0.2f * snap - 0.06f * hit) * h;
            Parts.Body.localRotation = Quaternion.Euler(pitch, 0f, roll);
            Wings(Mathf.Lerp(5f + 32f * s, 10f, glide) + 16f * rear - 14f * snap, Mathf.Lerp(28f * Mathf.Sin(beat - 1.1f) - 5f, 3f, glide), 9f * Mathf.Cos(beat) * (1f - glide));

            // The head stays level while the body tips, and looks about over the camp.
            float look = Mathf.Sin(now * 0.5f + seed) * 20f * (1f - walk) * (1f - aim);
            upper.localRotation = Quaternion.Euler(-0.9f * pitch - 26f * rear + 38f * snap + 10f * hit, look, -0.7f * roll);
            head.localRotation = Quaternion.Euler((5f + 3f * Mathf.Sin(now * 1.7f + seed)) * (1f - snap) + 26f * rear, 0f, 0f);
            // The tail trails the beat of the wings and swings out in a turn.
            float sway = Mathf.Clamp(yawVel * -0.06f, -14f, 14f);
            legL.localRotation = Quaternion.Euler(4f * Mathf.Sin(beat - 0.9f) - 0.4f * pitch, 8f * Mathf.Sin(now * 1.2f + seed) + sway, 0f);
            Knee(shinL, 9f * Mathf.Sin(beat - 2f));
            shinL.localRotation *= Quaternion.Euler(0f, 15f * Mathf.Sin(now * 1.2f + seed - 0.9f) + sway, 0f);
            // The feet trail behind in flight and reach out in a strike.
            float feet = 30f * walk * (1f - aim) - 45f * snap;
            legBL.localRotation = legBR.localRotation = Quaternion.Euler(feet + 4f * s, 0f, 0f);
            Knee(shinBL, 20f * walk); Knee(shinBR, 20f * walk);
        }

        // Both wings raised by these degrees (below 0 lowered), their outer halves by more, and swept forward.
        void Wings(float raise, float outer, float sweep)
        {
            if (limbs == null)
            {
                for (int i = 0; i < Parts.Flaps.Length; i++) Parts.Flaps[i].localRotation = Quaternion.Euler(0f, 0f, raise * Parts.FlapSides[i]);
                return;
            }
            legFR.localRotation = Quaternion.Euler(0f, -sweep, raise); legFL.localRotation = Quaternion.Euler(0f, sweep, -raise);
            shinFR.localRotation = Quaternion.Euler(0f, 0f, outer); shinFL.localRotation = Quaternion.Euler(0f, 0f, -outer);
        }

        // Its end: the wings fly up, it drops out of the air head first, hits the ground in a cloud of dust and lies there
        // with its wings spread, until it sinks away as every figure does.
        void Crash(float now)
        {
            float t = now - dyingSince;
            if (Ghost) t = Mathf.Min(t, 2.1f); // a replay's figure lies where it fell
            if (t > 3f) { Destroy(gameObject); return; }
            float fall = Mathf.Clamp01(t / CrashTime), flat = Mathf.SmoothStep(0f, 1f, (t - CrashTime) / 0.25f), loose = Mathf.SmoothStep(0f, 1f, fall) * (1f - flat);
            float gone = Mathf.Clamp01((t - 2.2f) / 0.8f), side = (EntityId & 1) == 0 ? 1f : -1f;
            Parts.Body.localPosition = new Vector3(0f, -(0.47f * fall * fall + 0.25f * gone) * Parts.Height, 0f);
            Parts.Body.localRotation = Quaternion.Euler(32f * loose + 3f * flat, 0f, side * (22f * loose + 7f * flat));
            Parts.Body.localScale = Vector3.one * (1f - gone * 0.4f);
            Wings(60f * loose - 9f * flat, 34f * loose - 12f * flat, -14f * flat);
            if (limbs != null)
            {
                upper.localRotation = Quaternion.Euler(-20f * loose + 14f * flat, 12f * side * flat, -84f * side * flat); // the long neck falls to one side
                head.localRotation = Quaternion.Euler(24f * loose + 14f * flat, 0f, 0f);
                legL.localRotation = Quaternion.Euler(20f * loose, 0f, 0f); shinL.localRotation = Quaternion.Euler(26f * loose - 9f * flat, 20f * side * flat, 0f);
                legBL.localRotation = legBR.localRotation = Quaternion.Euler(30f * loose + 75f * flat, 0f, 0f);
            }
            if (landed || t < CrashTime) return;
            landed = true;
            if (Fx != null) Fx.Dust(transform.position, 1.2f, FigureStyle.Low ? 4 : 14);
        }
    }
}
