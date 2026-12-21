using NUnit.Framework;

namespace AgeOfVillages.View.Tests
{
    /// <summary>The view tests give their own orders and count what comes of them: the town foreman stays out.</summary>
    [SetUpFixture]
    public class ForemanOffForOtherTests
    {
        [OneTimeSetUp] public void Off() { Foreman.Force = false; }
        [OneTimeTearDown] public void Back() { Foreman.Force = null; }
    }
}
