namespace AgeOfVillages.Sim
{
    /// <summary>What a figure should face this tick.</summary>
    public enum FacingLook : byte
    {
        /// <summary>Keep the heading it has.</summary>
        Hold,
        /// <summary>The way it walked this tick.</summary>
        Move,
        /// <summary>The thing it fights.</summary>
        Target,
    }

    /// <summary>
    /// Playtest: "sometimes heroes walk backwards". The rule the view turns its figures by, kept here so it can be
    /// tested without Unity: a figure that covered a stride this tick faces the way it walks, whatever it last shot
    /// at; one that stood (or was only shoved a little by its neighbours, see MovementSystem's separation) faces its
    /// target while it fights and otherwise keeps its heading. A jump too long for a walk (a recall) keeps the heading
    /// as well. Lengths are milli-tiles, as unit positions are. Pure: reads nothing but its arguments.
    /// </summary>
    public static class Facing
    {
        /// <summary>
        /// The shortest step in one tick that counts as walking. Above what the separation push moves a standing unit
        /// (40 a pair) and below the slowest walker (110 a tick, 77 in a sandstorm).
        /// </summary>
        public const int StrideMilli = 60;
        /// <summary>A step longer than this in one tick is a jump (a recall, a respawn), not a walk.</summary>
        public const int JumpMilli = 2000;
        /// <summary>A target nearer than this has no direction worth turning to.</summary>
        public const int NearMilli = 10;

        /// <summary>
        /// step: this tick's change of position. fighting: the figure is in a fight and knows where its target is.
        /// toTarget: from the figure to that target.
        /// </summary>
        public static FacingLook Choose(long stepX, long stepY, bool fighting, long toTargetX, long toTargetY)
        {
            long step = stepX * stepX + stepY * stepY;
            if (step >= (long)StrideMilli * StrideMilli && step <= (long)JumpMilli * JumpMilli) return FacingLook.Move;
            if (fighting && toTargetX * toTargetX + toTargetY * toTargetY > (long)NearMilli * NearMilli) return FacingLook.Target;
            return FacingLook.Hold;
        }
    }
}
