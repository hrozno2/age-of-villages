using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The small sign beside the score for the sound keys (M, - and =): that the sound is off, for as long as it is, and the
    /// new volume for two seconds after it changed.
    /// </summary>
    public sealed class SoundSign : IHudPart
    {
        const int Nothing = -1, Off = -2;

        Label sign;
        int shown, volume = -1;
        float until;

        public void Build(VisualElement root, MatchRunner runner)
        {
            if (sign != null) sign.RemoveFromHierarchy();
            sign = HudArt.Text("", "sound-sign hidden", root.Q("hud") ?? root, "sound-sign");
            shown = Nothing;
        }

        public void Refresh()
        {
            int now = Mathf.RoundToInt(GameSettings.Master * 100f);
            if (now != volume && volume >= 0) until = Time.unscaledTime + 2f;
            volume = now;
            int want = GameSettings.Muted ? Off : now == 0 || Time.unscaledTime < until ? now : Nothing;
            if (want == shown) return;
            shown = want;
            sign.EnableInClassList("hidden", want == Nothing);
            if (want != Nothing) sign.text = want == Off ? "Sound off. Press " + GameKeys.Mute.Name + "." : "Volume " + want + "%";
        }
    }
}
