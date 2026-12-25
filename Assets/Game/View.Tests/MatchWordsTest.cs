using NUnit.Framework;
using UnityEngine;

namespace AgeOfVillages.View.Tests
{
    /// <summary>What two players of a whole first match could not read on 24 December.</summary>
    public class MatchWordsTest
    {
        [Test]
        public void TheMenuSpeaksOfTrails() { StringAssert.DoesNotContain(" lane", Resources.Load<TextAsset>("menu").text); }
    }
}
