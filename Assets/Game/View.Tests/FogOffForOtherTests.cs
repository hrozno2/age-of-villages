using NUnit.Framework;

namespace AgeOfVillages.View.Tests
{
    /// <summary>Every view test but the fog's own was written for a match that shows both sides: the fog of war is off
    /// for them. <see cref="FogOfWarViewTest"/> turns it on for itself.</summary>
    [SetUpFixture]
    public class FogOffForOtherTests
    {
        [OneTimeSetUp] public void Off() { FogOfWar.Force = false; }
        [OneTimeTearDown] public void Back() { FogOfWar.Force = null; }
    }
}
