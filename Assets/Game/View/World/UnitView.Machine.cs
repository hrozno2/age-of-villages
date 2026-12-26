using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The war machines: wheels that turn with the ground covered, a hull that rides level and is thrown back by its own
    /// gun, and, where one was destroyed, a burnt wreck with nobody aboard and two of its wheels beside it.
    /// </summary>
    public sealed partial class UnitView
    {
        const float WreckDown = 0.35f, WreckSinks = 4.5f, WreckGone = 6f;
        Transform[] wheels;
        Vector3[] axles;

        /// <summary>Shots fired so far.</summary>
        public int Shots { get { return shots; } }

        // The gun's mouth, seen from the middle of the wheels.
        Vector3 Mouth { get { return new Vector3(0f, style.MouthUp, style.MouthAhead) * Parts.Height; } }

        void FindWheels()
        {
            wheels = legBL != null ? new[] { legFL, legFR, legBL, legBR } : new[] { legFL, legFR };
            axles = System.Array.ConvertAll(wheels, w => w.localPosition);
            style.Stride = axles[0].y * Mathf.PI * 2f; // the ground covered in a turn, so phase is how far the wheels have turned
        }

        void Roll(float now, float before, float walk)
        {
            if (!IsVisible) return;
            float back = Kick(now - attackAt, 0.03f, 7f) * style.Recoil;
            Parts.Body.localPosition = new Vector3(0f, 0f, -back);
            Parts.Body.localRotation = Quaternion.Euler(-back * 20f, 0f, Stunned ? Mathf.Sin(now * 7f + seed) * 3f : 0f);
            if (Fx != null && walk > 0.5f && (int)(before / Mathf.PI) != (int)(phase / Mathf.PI)) Fx.Step(transform.position - transform.forward * 0.4f, 0.34f);
            if (wheels == null) return;
            for (int i = 0; i < wheels.Length; i++) wheels[i].localRotation = Quaternion.Euler((phase - back / axles[i].y) * Mathf.Rad2Deg, 0f, 0f);
            // A Gatling's barrels come round by one with every shot.
            if (neck != null) neck.localRotation = Quaternion.Euler(0f, 0f, (shots + Mathf.Clamp01((now - attackAt) / 0.3f)) * 60f);
        }

        void RenderWreck(float now)
        {
            float t = now - dyingSince;
            if (Ghost) t = Mathf.Min(t, WreckSinks); // a replay's wreck lies where it is
            if (t > WreckGone) { Destroy(gameObject); return; }
            if (!landed) { landed = true; Break(); }
            transform.localPosition = Current + Vector3.down * (Mathf.Clamp01((t - WreckSinks) / (WreckGone - WreckSinks)) * Parts.Height);
            if (wheels == null) return;
            // The wheels of one side come off and lie down, and the hull drops onto the place where they were.
            float side = (EntityId & 1) == 0 ? 1f : -1f, down = Mathf.Clamp01(t / WreckDown);
            down *= down;
            var lean = Quaternion.Euler(0f, 0f, side * -23f * down);
            var level = Quaternion.Inverse(lean);
            var foot = new Vector3(axles[0].x * side < 0f ? axles[0].x : -axles[0].x, 0f, 0f); // of the wheels that hold
            var at = foot - lean * foot;
            Parts.Body.localPosition = at;
            Parts.Body.localRotation = lean;
            for (int i = 0; i < wheels.Length; i++)
            {
                if (axles[i].x * side < 0f) continue;
                wheels[i].localPosition = level * (Vector3.Lerp(axles[i], new Vector3(axles[i].x * 1.8f, 0.04f, axles[i].z * 1.4f), down) - at);
                wheels[i].localRotation = level * Quaternion.Euler(0f, 0f, side * -85f * down);
            }
            if (neck != null) neck.localRotation = Quaternion.Euler(28f * down, 0f, 0f);
        }

        void Break()
        {
            if (gift != null) gift.gameObject.SetActive(false);
            var pieces = limbs ?? PlaceholderModels.RigUnit(gameObject, DefId, Owner); // on Low it comes in pieces only now
            if (pieces != null)
            {
                Use(pieces);
                if (wheels == null) FindWheels();
                upper.localScale = Vector3.zero; // nobody aboard
            }
            Paint(ViewArt.Require().WreckMaterial);
            if (Fx != null) Fx.Wreck(transform.position, Parts.Height);
        }

        // A replay's machine stands whole again.
        void Mend()
        {
            if (wheels == null || upper.localScale.x > 0f) return;
            upper.localScale = Vector3.one;
            for (int i = 0; i < wheels.Length; i++) wheels[i].localPosition = axles[i];
            Paint(cull is SkinnedMeshRenderer ? ViewArt.Require().TravelMaterial : ViewArt.Require().FigureMaterial);
        }

        bool haunted;

        /// <summary>Hag Covens: it got up as a ghost, pale from head to foot.</summary>
        public void Haunt()
        {
            if (haunted) return;
            haunted = true;
            Paint(ViewArt.Require().GhostMaterial);
        }

        void Paint(Material material)
        {
            foreach (var r in Parts.Body.GetComponentsInChildren<Renderer>()) r.sharedMaterial = material;
        }
    }
}
