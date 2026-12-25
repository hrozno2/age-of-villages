using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// How the animals built by PlaceholderModels.FourLegs.cs move. Their upper limb is the neck with the head on it, the head
    /// limb the lower jaw and the left leg the tail. One set of motions for all; each kind has its own step (below).
    /// </summary>
    public sealed partial class UnitView
    {
        /// <summary>A kind's way of moving; angles in degrees, lengths in its own heights.</summary>
        struct Manner
        {
            /// <summary>When each leg comes forward, in parts of a full step: hind left, hind right, fore left, fore right.</summary>
            public Vector4 Beat;
            /// <summary>How far a leg swings, how high its foot folds up, how the body rolls and how it winds from side to side.</summary>
            public float Swing, Fold, Roll, Wind;
            /// <summary>How the head is carried on the way (below 0 up), and how low it goes to sniff the ground.</summary>
            public float Carry, Sniff;
            /// <summary>An attack: how far it rears back, lunges forward and opens its jaws, and how a forepaw swipes.</summary>
            public float Rear, Lunge, Gape, Swipe;
            /// <summary>How far the tail streams out on the way and in a fight. Dead: how far it rolls over, and how high its middle
            /// lies then.</summary>
            public float Tail, Over, Lie;
        }

        static Manner MannerOf(string id)
        {
            var trot = new Vector4(0.5f, 0f, 0f, 0.5f); var amble = new Vector4(0f, 0.5f, 0.2f, 0.7f);
            switch (id)
            {
                case "grizzly": return new Manner { Beat = amble, Swing = 24f, Fold = 34f, Roll = 5f, Wind = 5f, Carry = 6f, Sniff = 26f, Rear = 24f, Lunge = 0.16f, Gape = 26f, Swipe = 70f, Tail = 8f, Over = 78f, Lie = 0.16f };
                case "lanterneye": return new Manner { Beat = new Vector4(0f, 0.5f, 0.25f, 0.75f), Swing = 27f, Fold = 52f, Roll = 2f, Wind = 4f, Carry = 12f, Sniff = 24f, Rear = 7f, Lunge = 0.4f, Gape = 34f, Swipe = 50f, Tail = 14f, Over = 84f, Lie = 0.07f };
                case "mudjaw": return new Manner { Beat = trot, Swing = 20f, Fold = 22f, Roll = 3f, Wind = 9f, Rear = 5f, Lunge = 0.34f, Gape = 32f, Over = 172f, Lie = 0.52f };
                case "hollowback": return new Manner { Beat = amble, Swing = 19f, Fold = 24f, Roll = 4f, Wind = 3f, Carry = 5f, Sniff = 14f, Rear = 13f, Lunge = 0.14f, Gape = 20f, Tail = 8f, Over = 76f, Lie = 0.17f };
                default: return new Manner { Beat = trot, Swing = 30f, Fold = 55f, Roll = 1.5f, Wind = 2f, Carry = 14f, Sniff = 42f, Rear = 9f, Lunge = 0.34f, Gape = 30f, Tail = 22f, Over = 84f, Lie = 0.07f };
            }
        }

        Manner step;

        // Where a leg is in its step: x from 1 (behind) to -1 (in front), y how high its foot is.
        static Vector2 Stride(float phase, float beat)
        {
            float a = phase - beat * Mathf.PI * 2f;
            return new Vector2(-Mathf.Sin(a), Mathf.Max(0f, Mathf.Cos(a)));
        }

        void Beast(float now, float walk)
        {
            if (step.Swing == 0f) step = MannerOf(DefId);
            float h = Parts.Height, idle = (1f - walk) * (1f - aim);
            Vector2 bl = Stride(phase, step.Beat.x), br = Stride(phase, step.Beat.y), fl = Stride(phase, step.Beat.z), fr = Stride(phase, step.Beat.w);
            // An attack: it gathers itself, jaws opening, then lunges and snaps.
            float since = now - attackAt, hit = Kick(now - hitAt, 0.04f, 8f);
            float snap = since >= 0f && since < 0.38f ? Mathf.Sin(since / 0.38f * Mathf.PI) : 0f;
            float rear = nextAttackAt > 0f && aim > 0.5f ? (1f - Mathf.Clamp01((nextAttackAt - now) / 0.45f)) * (1f - snap) : 0f;
            float swipe = step.Swipe * (rear + snap);

            // Fur and ribs rise and fall; now and then it lowers its nose to the ground, or looks round.
            float breath = Mathf.Sin(now * (2.2f + 2f * aim) + seed);
            float mood = Mathf.Repeat(now * 0.11f + seed, 1f), sniff = idle * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Min(mood - 0.5f, 0.95f - mood) / 0.1f));
            float look = idle * (1f - sniff) * 34f * Mathf.Sin(now * 0.53f + seed * 3f) * Mathf.Abs(Mathf.Sin(now * 0.31f + seed));

            float s = Mathf.Sin(phase), pitch = -step.Rear * rear + step.Rear * 0.25f * snap - 5f * hit;
            float up = Mathf.Max(0f, Mathf.Sin(-pitch * Mathf.Deg2Rad)) * 0.3f; // rearing, its forehand comes up and its hind feet stay down
            Parts.Body.localPosition = new Vector3(0f, up + walk * 0.035f * Mathf.Abs(Mathf.Cos(phase)) + 0.008f * breath * idle, step.Lunge * snap - 0.08f * rear - 0.05f * hit) * h;
            Parts.Body.localRotation = Quaternion.Euler(pitch, step.Wind * s * walk, step.Roll * s * walk + (Stunned ? Mathf.Sin(now * 6f) * 7f : 0f));

            float swing = step.Swing * walk, fold = step.Fold * walk;
            // The hind feet stay where they stand while the body rears.
            legBL.localRotation = Quaternion.Euler(bl.x * swing - pitch, 0f, 0f); legBR.localRotation = Quaternion.Euler(br.x * swing - pitch, 0f, 0f);
            legFL.localRotation = Quaternion.Euler(fl.x * swing - pitch * 0.4f, 0f, 0f);
            legFR.localRotation = Quaternion.Euler(fr.x * swing - pitch * 0.4f - swipe * (1f - 1.6f * snap), 0f, swipe * 0.25f);
            Knee(shinBL, -0.7f * fold * bl.y); Knee(shinBR, -0.7f * fold * br.y);
            Knee(shinFL, fold * fl.y); Knee(shinFR, fold * fr.y + swipe * 0.5f * rear);

            upper.localRotation = Quaternion.Euler(step.Carry * walk + step.Sniff * sniff - pitch * 0.8f - 10f * rear + 14f * snap + 8f * hit - 3f * walk * Mathf.Cos(phase * 2f), look - step.Wind * s * walk, -0.6f * step.Roll * s * walk);
            head.localRotation = Quaternion.Euler(step.Gape * Mathf.Max(rear, snap * (1f - snap) * 3f) + (3f + 2f * breath) * (0.4f + walk), 0f, 0f);
            float wag = 8f * Mathf.Sin(now * 1.3f + seed) + Mathf.Clamp(yawVel * -0.06f, -18f, 18f);
            legL.localRotation = Quaternion.Euler(step.Tail * Mathf.Max(walk, aim) + 0.3f * step.Tail * walk * Mathf.Cos(phase * 2f), wag - 1.5f * step.Wind * s * walk, 0f);
        }

        // Down on its side, legs folding, neck and jaw slack. e runs from 0 to 1 as it falls.
        void Slump(float e)
        {
            if (step.Swing == 0f) step = MannerOf(DefId);
            float dir = Mathf.Sign(fallRoll), limp = step.Over > 90f ? 40f * e : 0f; // on its back its legs drop outward
            Parts.Body.localRotation = Quaternion.Euler(0f, 0f, step.Over * dir * e);
            Parts.Body.localPosition += new Vector3(0f, step.Lie * Parts.Height * e, 0f);
            legBL.localRotation = Quaternion.Euler(-16f * e, 0f, -limp); legBR.localRotation = Quaternion.Euler(14f * e, 0f, limp);
            legFL.localRotation = Quaternion.Euler(20f * e, 0f, -limp); legFR.localRotation = Quaternion.Euler(-24f * e, 0f, limp);
            Knee(shinBL, -22f * e); Knee(shinBR, -40f * e); Knee(shinFL, 34f * e); Knee(shinFR, 52f * e);
            upper.localRotation = Quaternion.Euler((step.Over > 90f ? -7f : 16f) * e, 0f, -14f * dir * e); // one on its back lets it sink the other way
            head.localRotation = Quaternion.Euler(13f * e, 0f, 0f);
            legL.localRotation = Quaternion.Euler((step.Over > 90f ? 7f : 0f) * e, 0f, 0f);
        }
    }
}
