namespace AgeOfVillages.Sim
{
    /// <summary>The only way to change a match. Player is the issuing player's index.</summary>
    public abstract class Command
    {
        public int Player;
    }

    /// <summary>Queue a building for the player's builder. Def is a building def index.</summary>
    public sealed class PlaceBuilding : Command
    {
        public int Def;
        public TilePos Origin;
    }

    /// <summary>
    /// Sends the player's builder to gather by hand at a resource point (an index into the map's ResourcePoints), with
    /// no building; -1 stops. Building orders come first, and the builder goes back to it afterwards.
    /// </summary>
    public sealed class GatherByHand : Command
    {
        public int Point;
    }

    /// <summary>Put a unit def index into a formation board slot; -1 clears it.</summary>
    public sealed class SetBoardSlot : Command
    {
        public int Slot;
        public int UnitDef;
    }

    /// <summary>0..Points.Length-1 targets a capture point; Points.Length the enemy town; Points.Length+1 home (Defend town). See <see cref="Targets"/>.</summary>
    public sealed class SetTarget : Command
    {
        public int TargetId;
    }

    /// <summary>Puts Count of the player's people on a complete building that takes workers (0..its def's workers).</summary>
    public sealed class SetWorkers : Command
    {
        public int BuildingId;
        public int Count;
    }

    /// <summary>
    /// Returns one of the player's complete buildings that take workers to filling itself: clears hand-set, and it
    /// takes the free workers it needs at once, as when it was finished.
    /// </summary>
    public sealed class AutoWorkers : Command
    {
        public int BuildingId;
    }

    /// <summary>
    /// Trades at one of the player's marketplaces: Give is Gold and Get is Wood or Food (buying), or Give is Wood or
    /// Food and Get is Gold (selling). Amounts come from the rules.
    /// </summary>
    public sealed class Trade : Command
    {
        public int MarketId;
        public Resource Give, Get;
    }

    /// <summary>
    /// Sets how boldly one of the player's heroes fights: when it retreats, whether it chases and fights under towers.
    /// Hero is the slot within the player's team; a slot the team does not have is ignored.
    /// </summary>
    public sealed class SetHeroStance : Command
    {
        public int Hero;
        public HeroStance Stance;
    }

    /// <summary>
    /// Sets what one of the player's heroes goes for: pushing the lane, hunting the enemy hero, taking points or
    /// guarding home. Hero is the slot within the player's team; a slot the team does not have is ignored.
    /// </summary>
    public sealed class SetHeroFocus : Command
    {
        public int Hero;
        public HeroFocus Focus;
    }

    public sealed class Resign : Command
    {
    }

    // Stream C
    /// <summary>Starts the player's town hall on the next hall tier (see <see cref="TownTech.CheckTier"/>).</summary>
    public sealed class BuyHallTier : Command
    {
        /// <summary>The player's button in the core game: a tier that cannot be paid yet is put in line, or taken out of it again.</summary>
        public bool Wait;
    }

    /// <summary>Starts one of the player's buildings on its next level (see <see cref="TownTech.CheckLevel"/>).</summary>
    public sealed class BuyLevel : Command
    {
        public int BuildingId;
    }

    /// <summary>Starts research Research (an index into tech.research) at one of the player's buildings (see <see cref="TownTech.CheckResearch"/>).</summary>
    public sealed class StartResearch : Command
    {
        public int BuildingId;
        public int Research;
    }

    /// <summary>Starts one of the player's towers on its upgrade into building def Into (see <see cref="TownTech.CheckUpgrade"/>).</summary>
    public sealed class UpgradeTower : Command
    {
        public int BuildingId;
        public int Into;
    }

    /// <summary>Fuses the token in board slot Slot with matching ones into one of the next star (see <see cref="Fusion.Check"/>).</summary>
    public sealed class FuseTokens : Command
    {
        public int Slot;
    }

    /// <summary>Swaps the tokens, with their stars, of board slots From and To (see <see cref="Board.Move"/>).</summary>
    public sealed class MoveBoardToken : Command
    {
        public int From, To;
    }
    // end stream C

    // Hero Shop
    /// <summary>Queues a craft of Item (an index into shop.items) at the player's Hero Shop (see <see cref="ShopSystem.CheckCraft"/>).</summary>
    public sealed class QueueCraft : Command
    {
        public int Item;
    }

    /// <summary>Turns the player's "Craft what the team wants" toggle on or off.</summary>
    public sealed class SetShopAuto : Command
    {
        public bool On;
    }

    /// <summary>Moves the hero in team slot Hero one place up (first served sooner) or down the shop's serving order.</summary>
    public sealed class MoveServing : Command
    {
        public int Hero;
        public bool Up;
    }
    // end Hero Shop

    // Morale
    /// <summary>Praise (or, with Praise false, flame) the hero in team slot Hero, or the whole team with Hero -1; then a cooldown.</summary>
    public sealed class Cheer : Command
    {
        public int Hero;
        public bool Praise;
    }
    // end Morale

    // Town-wall round
    /// <summary>Buys the Town Wall at level 1: the ring rises round the town section by section (see <see cref="FortSystem"/>).</summary>
    public sealed class BuyTownWall : Command
    {
    }

    /// <summary>Starts the Town Wall on its next level (see <see cref="FortSystem.CheckUpgrade"/>).</summary>
    public sealed class UpgradeTownWall : Command
    {
    }

    /// <summary>Heals every Town Wall section and raises the lost ones again (see <see cref="FortSystem.RepairPrice"/>).</summary>
    public sealed class RepairTownWall : Command
    {
    }

    /// <summary>Fortifies one of the player's camps or Depots: more health and a guard post beside it.</summary>
    public sealed class FortifyBuilding : Command
    {
        public int BuildingId;
    }

    /// <summary>Turns hauler escorts on or off (on needs the escort building; they cost a wage per minute).</summary>
    public sealed class SetHaulerEscort : Command
    {
        public bool On;
    }
    // end Town-wall round

    // Meeting House round
    /// <summary>Picks one boon at the player's Meeting House (one pick per house level; picks are permanent).</summary>
    public sealed class PickBoon : Command
    {
        public int BuildingId;
        public Boon Boon;
    }
    // end Meeting House round

    // Loop-shop round
    /// <summary>Picks the build path (an index into the hero's paths, see <see cref="BuildPaths"/>) the shop crafts for the hero in team slot Hero.</summary>
    public sealed class SetBuildPath : Command
    {
        public int Hero, Path;
    }

    /// <summary>Sends the supply wagon from the hall to hand the heroes in the field their shelved items (see <see cref="SupplyWagons.Check"/>).</summary>
    public sealed class SendSupplyWagon : Command
    {
    }
    // end loop-shop round

    // Economy catch-up round (see EconSystem)
    /// <summary>Turns the catch-up discount on Hero Shop items on or off (it only applies while the heroes are behind).</summary>
    public sealed class SetDiscount : Command
    {
        public bool On;
    }

    /// <summary>Provisions: heroes riding out of town take food along and heal on the way (paid per hero, while on).</summary>
    public sealed class SetProvisions : Command
    {
        public bool On;
    }

    /// <summary>Patches up one of the player's lane towers with wood.</summary>
    /// <remarks>In the core game any building of the player's but the hall and the Town Wall.</remarks>
    public sealed class RepairLaneTower : Command
    {
        public int BuildingId;
    }

    /// <summary>Bounty posters: for a few minutes the heroes earn more gold from kills and towers.</summary>
    public sealed class PostBounty : Command
    {
    }

    /// <summary>Hired hands: extra tokens on the board for a few minutes, paid in food.</summary>
    public sealed class HireHands : Command
    {
    }

    /// <summary>Loss-feedback round: a feast for the heroes, paid in food: for a while they hit harder and heal faster,
    /// and the dead ones come back sooner (see <see cref="EconSystem.CheckFeast"/>).</summary>
    public sealed class Feast : Command
    {
    }
    // end economy catch-up round
}
