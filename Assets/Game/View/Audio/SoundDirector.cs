using System;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>Where the ears are: the camera's focus on the ground, its height, and its right vector for panning.</summary>
    public struct ListenerPose
    {
        public Vector3 Focus, Right;
        public float Height;
        /// <summary>Tests: treat every sound as right under the camera (the loudest case).</summary>
        public bool Everywhere;
    }

    /// <summary>A voice to start: which pooled source, how loud (AudioSource volume), pan, pitch and start delay.</summary>
    public struct PlannedVoice
    {
        public int Slot;
        public Sound Sound;
        public float Volume, Pan, Pitch, Delay;
    }

    /// <summary>
    /// Turns sound events into voices: the distance and zoom from the camera, the per-sound gain, jitter and pitch
    /// spread from audio.json, and the <see cref="VoiceLimiter"/> that keeps the mix under its peak budget (the beds'
    /// share is reserved first). Pure apart from Vector3, so tests drive it without an audio device.
    /// </summary>
    public sealed class SoundDirector
    {
        readonly AudioTuning tuning;
        readonly float[] peak, seconds;
        public readonly VoiceLimiter Limiter;
        /// <summary>The peak the two beds can add together (reserved from the mix budget).</summary>
        public readonly float BedAmp;

        public SoundDirector(AudioTuning tuning, float[] clipPeak, float[] clipSeconds)
        {
            this.tuning = tuning;
            peak = clipPeak; seconds = clipSeconds;
            BedAmp = peak[(int)Sound.Music] * tuning.musicGain + peak[(int)Sound.Wind] * tuning.windGain;
            Limiter = new VoiceLimiter(tuning.maxVoices, peak.Length, Mathf.Max(0f, tuning.mixBudget - BedAmp), tuning.minGrant);
        }

        /// <summary>0..1 loudness of a world sound for this pose, and its stereo pan.</summary>
        public static float Attenuation(Vector3 at, ListenerPose pose, ListenerTuning t, out float pan)
        {
            pan = 0f;
            if (pose.Everywhere) return 1f;
            float h = Mathf.Clamp(pose.Height, t.minHeight, t.maxHeight);
            float r = t.refDistance + t.refPerHeight * h;
            var off = at - pose.Focus;
            off.y = 0f;
            float d = off.magnitude;
            if (d >= r * t.cutoff) return 0f;
            float q = d / r;
            float zoom = Mathf.Lerp(1f, t.farZoomGain, Mathf.InverseLerp(t.minHeight, t.maxHeight, h));
            // Fade the last part to exactly 0 at the cutoff, so nothing pops in at the edge.
            float edge = Mathf.Clamp01((t.cutoff - q) / (t.cutoff * 0.25f));
            var right = pose.Right; right.y = 0f;
            if (right.sqrMagnitude > 1e-6f) pan = Mathf.Clamp(Vector3.Dot(off, right.normalized) / (r * t.panWidth), -t.maxPan, t.maxPan);
            return zoom * edge / (1f + q * q);
        }

        static float Hash01(int a, int b)
        {
            unchecked
            {
                uint h = (uint)a * 374761393u + (uint)b * 668265263u;
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
            }
        }

        /// <summary>Plans a voice for the event at time now (seconds); false if it is silent here or the mix has no room.</summary>
        public bool Plan(AudioEvent e, double now, ListenerPose pose, int salt, out PlannedVoice v)
        {
            v = default;
            var st = tuning.For(e.Sound);
            float pan = 0f;
            float att = e.Global ? 1f : Attenuation(e.Pos, pose, tuning.listener, out pan);
            float clipPeak = peak[(int)e.Sound];
            float amp = clipPeak * st.gain * att;
            if (amp < 0.002f) return false;
            float pitch = 1f + (Hash01(e.Seed, salt) * 2f - 1f) * st.pitchSpread;
            float delay = st.jitter * Hash01(e.Seed + 17, salt);
            double start = now + delay, end = start + seconds[(int)e.Sound] / pitch;
            int slot = Limiter.Start((int)e.Sound, now, start, end, amp, st.priority, st.maxVoices, st.minInterval, out float granted);
            if (slot < 0) return false;
            v = new PlannedVoice { Slot = slot, Sound = e.Sound, Volume = Math.Min(1f, granted / clipPeak), Pan = pan, Pitch = pitch, Delay = delay };
            return true;
        }
    }
}
