using UnityEngine;

namespace AgeOfVillages.View
{
    // A new soldier comes out of a door: drawn in the doorway first, it walks over to where the rules have it. It counts
    // the match's ticks, so it keeps pace at any speed and stands still in the pause.
    public sealed partial class UnitView
    {
        const float ComePace = 2.6f; // tiles a second on top of its own walk
        const int ComeMost = 45;
        Vector3 comeFrom, comeBy;
        float comeFirst; // the share of the way that is the first leg, out of the door
        int comeTick, comeTicks;

        /// <summary>Still on its way from the door to its place.</summary>
        public bool Coming { get { return comeTick < comeTicks; } }

        /// <summary>Starts it at from (inside a door or a tent), past by (the step before the door).</summary>
        public void ComeFrom(Vector3 from, Vector3 by)
        {
            comeFrom = WorldGround.On(from); comeBy = WorldGround.On(by);
            float one = Vector3.Distance(comeFrom, comeBy), two = Vector3.Distance(comeBy, Current);
            comeFirst = one / Mathf.Max(0.01f, one + two);
            comeTick = -1; // the tick it is made in is not a step yet
            comeTicks = Mathf.Clamp(Mathf.CeilToInt((one + two) / ComePace / MatchRunner.TickSeconds), 1, ComeMost);
            transform.localPosition = lastPos = comeFrom;
            Face(comeBy - comeFrom);
        }

        /// <summary>Turns it this way at once.</summary>
        public void Face(Vector3 way)
        {
            if (way.x == 0f && way.z == 0f) return;
            yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
            transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        }

        Vector3 Arriving(Vector3 place, float alpha)
        {
            float t = Mathf.Clamp01((comeTick + alpha) / comeTicks);
            return WorldGround.On(t < comeFirst ? Vector3.Lerp(comeFrom, comeBy, t / comeFirst) : Vector3.Lerp(comeBy, place, (t - comeFirst) / Mathf.Max(0.01f, 1f - comeFirst)));
        }
    }
}
