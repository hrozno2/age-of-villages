using System;
using System.Collections.Generic;
using UnityEngine;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// The player's own preferences, put back as they were when the test ends: a key that was not there is gone again.
    /// With no keys named, every key the campaign's recordings and prizes write.
    /// </summary>
    public sealed class KeptPrefs : IDisposable
    {
        public static readonly string[] Campaign = { "audiolog.found", "audiolog.heard", "audiolog.on", CampaignUnlocks.LongWinterKey };

        readonly List<Action> back = new List<Action>();

        public KeptPrefs(params string[] keys)
        {
            foreach (var k in keys.Length > 0 ? keys : Campaign)
            {
                string key = k;
                if (!PlayerPrefs.HasKey(key)) { back.Add(() => PlayerPrefs.DeleteKey(key)); continue; }
                // A key is a number, a fraction or a text: the wrong reading gives the fallback back.
                int a = PlayerPrefs.GetInt(key, int.MinValue), b = PlayerPrefs.GetInt(key, int.MaxValue);
                float f = PlayerPrefs.GetFloat(key, float.MinValue);
                if (a == b) back.Add(() => PlayerPrefs.SetInt(key, a));
                else if (f != float.MinValue) back.Add(() => PlayerPrefs.SetFloat(key, f));
                else { string text = PlayerPrefs.GetString(key, ""); back.Add(() => PlayerPrefs.SetString(key, text)); }
            }
        }

        public void Dispose()
        {
            foreach (var one in back) one();
            back.Clear();
            PlayerPrefs.Save();
        }
    }
}
