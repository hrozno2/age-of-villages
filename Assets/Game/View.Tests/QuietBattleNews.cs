using NUnit.Framework;

namespace AgeOfVillages.View.Tests
{
    /// <summary>The card about what is new in a campaign battle holds the match until it is read: off in every test but its own.</summary>
    [SetUpFixture]
    public class QuietBattleNews
    {
        [OneTimeSetUp] public void Off() { BattleNewsHud.Off = true; }
        [OneTimeTearDown] public void On() { BattleNewsHud.Off = false; }
    }
}
