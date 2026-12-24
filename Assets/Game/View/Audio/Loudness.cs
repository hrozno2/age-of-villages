using System;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The last step of the game's sound, on the listener: lifts the whole mix to a normal loudness, and holds it just under
    /// full scale in the few moments when that would be too much, so nothing ever clips.
    /// </summary>
    public sealed class Loudness : MonoBehaviour
    {
        const float Ceiling = 0.89f, Release = 1f / 20000f; // -1 dB; back to the full lift within half a second

        float gain, held = 1f;

        void Awake() { gain = AudioTuning.Load().loudness; }

        void OnAudioFilterRead(float[] data, int channels) { held = Lift(data, channels, gain, held); }

        /// <summary>Lifts the samples by gain. Held is how much of the lift the last block was left with (1: all of it); returns the same for this one.</summary>
        public static float Lift(float[] data, int channels, float gain, float held)
        {
            for (int i = 0; i < data.Length; i += channels)
            {
                float top = 0f;
                for (int c = 0; c < channels; c++) top = Math.Max(top, Math.Abs(data[i + c]) * gain);
                held = Math.Min(1f, held + Release);
                if (top * held > Ceiling) held = Ceiling / top;
                for (int c = 0; c < channels; c++) data[i + c] *= gain * held;
            }
            return held;
        }
    }
}
