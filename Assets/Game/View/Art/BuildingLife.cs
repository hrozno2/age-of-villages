using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Buildings lane: the live pieces of one building model beyond <see cref="ModelParts"/>: hanging signs and lanterns
    /// that swing, pump rods that rock, horse heads that bob at the rail, a tower's turning gun head and its muzzle, the
    /// forge mouths that glow, the Tesla gaps that spark, the lamps that light at dusk, the timber frame shown while it
    /// is built, the loose boards of a damaged building and its rubble. Plain data: <see cref="TownLife"/> animates
    /// every building in one pass and <see cref="BuildingView"/> switches the stages.
    /// </summary>
    public sealed class BuildingLife : MonoBehaviour
    {
        public string Skin = FactionLook.Default;
        public Transform[] Swings = new Transform[0];
        public Transform[] Rockers = new Transform[0];
        public Transform[] Heads = new Transform[0];
        /// <summary>The tower's gun head, turned about its pivot's y axis toward the target; null on other buildings.</summary>
        public Transform Turret;
        /// <summary>The muzzle, in the turret's space.</summary>
        public Vector3 Muzzle;
        /// <summary>Points in the body's space.</summary>
        public Vector3[] Forges = new Vector3[0], Sparks = new Vector3[0], Lamps = new Vector3[0];
        public GameObject Frame, Boards, Rubble;

        /// <summary>Set by the view: the yaw the turret turns toward, and the recoil kick (1 just fired, decays).</summary>
        [System.NonSerialized] public float AimYaw, Recoil;
        [System.NonSerialized] public bool Aiming;
        /// <summary>A per-building phase so neighbours do not swing in step.</summary>
        [System.NonSerialized] public float Phase;
        /// <summary>TownLife's state: the gun's shown yaw and its rest position.</summary>
        [System.NonSerialized] public float TurretYaw;
        [System.NonSerialized] public Vector3 TurretRest;
        [System.NonSerialized] public bool TurretReady;

        void Awake() { Phase = Random.Range(0f, 20f); }
    }
}
