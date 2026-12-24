using NUnit.Framework;

namespace AgeOfVillages.View.Tests
{
    /// <summary>Many view tests open the match scene by itself and were written for the old game: they play it until both are
    /// deleted. Everything started from the menu plays the core game, here as in the app.</summary>
    [SetUpFixture]
    public class OldGameForOtherTests
    {
        [OneTimeSetUp] public void On() { MatchWiring.OldGame = true; }
        [OneTimeTearDown] public void Back() { MatchWiring.OldGame = false; }
    }
}
