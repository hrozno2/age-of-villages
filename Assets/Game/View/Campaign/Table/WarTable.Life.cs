using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace AgeOfVillages.View
{
    // What moves on the war table: ships on the sea lanes, a train on the longest road inside one nation, birds, the
    // volcano's and the threatened towns' smoke; and the show at the end of a turn, when each army marches along its
    // trail, rings the town and its colour runs over the land. Nothing of the first part moves at Low graphics.
    public sealed partial class WarTable
    {
        /// <summary>One army's move: it marches, rings the town, and takes it (the holder changes) or is thrown back.</summary>
        public struct Beat
        {
            public int From, To, Faction;
            /// <summary>No outcome yet: the army stays round the town until a later beat brings it.</summary>
            public bool Waits;
            public bool Won;
            /// <summary>Who held the town before it fell.</summary>
            public int Before;
            public string Caption;
        }

        const float MarchTime = 0.95f, SiegeTime = 0.5f, ResultTime = 0.8f, LongestShow = 7.2f;

        sealed class Playing
        {
            public Beat Beat;
            public List<Vector3> Road;
            public Task<byte[]> Flow;
            public bool Turned;
            public float Start, March, Siege, Result;
            public float End { get { return Start + March + Siege + Result; } }
        }

        readonly List<Playing> show = new List<Playing>();
        readonly Dictionary<int, WarRegion> later = new Dictionary<int, WarRegion>();
        readonly Dictionary<int, int> waiting = new Dictionary<int, int>(); // the town under siege, and by whom
        readonly List<Beat> queued = new List<Beat>(); // moves that came before the land was ready
        byte[] flowBytes;
        float showTime;
        Mesh riders, ship, engine, wagon, bird, puff;
        readonly List<WarScenery.Trail> lanes = new List<WarScenery.Trail>();
        bool[] threatened;

        /// <summary>True while a turn's marches are being shown.</summary>
        public bool ShowRunning { get { return show.Count > 0 || queued.Count > 0 && work != null; } }
        /// <summary>The words for the march on show, or null.</summary>
        public string ShowCaption { get; private set; }
        /// <summary>The town the show is at, or -1.</summary>
        public int ShowAt { get; private set; } = -1;

        void BuildLife()
        {
            riders = Own(WarTowns.Riders().ToMesh("War table riders"));
            puff = Own(WarTowns.Puff().ToMesh("War table puff"));
            if (threatened == null) threatened = new bool[count];
            if (low) return;
            ship = Own(WarTowns.Ship().ToMesh("War table ship"));
            engine = Own(WarTowns.Engine(true).ToMesh("War table engine"));
            wagon = Own(WarTowns.Engine(false).ToMesh("War table wagon"));
            bird = Own(WarTowns.Bird().ToMesh("War table bird"));
            foreach (var r in scenery.Roads) if (r.ByWater && r.Line.Count > 10 && lanes.Count < 5) lanes.Add(r);
        }

        /// <summary>Smoke rises over a town that a rival has set its eyes on.</summary>
        public void Threaten(int i, bool on) { if (threatened == null) threatened = new bool[count]; if (threatened[i] != on) { threatened[i] = on; redraw = true; } }

        // ---------------- The show ----------------

        /// <summary>
        /// Plays these moves one after another, all of them within a few seconds however many there are. Call it before
        /// the regions are <see cref="Set"/>: the towns in it keep their old look until their beat comes.
        /// </summary>
        public void Play(List<Beat> beats)
        {
            if (beats == null || beats.Count == 0) return;
            if (!Ready) { queued.AddRange(beats); return; }
            float full = 0f;
            foreach (var b in beats) full += MarchTime + SiegeTime + (b.Waits ? 0f : ResultTime);
            float k = Mathf.Min(1f, LongestShow / full), at = show.Count > 0 ? show[show.Count - 1].End : 0f;
            if (show.Count == 0) showTime = 0f;
            foreach (var b in beats)
            {
                bool there = waiting.TryGetValue(b.To, out int by) && by == b.Faction;
                var p = new Playing { Beat = b, Start = at, March = there || b.From < 0 ? 0.05f : MarchTime * k, Siege = SiegeTime * k * (there ? 0.5f : 1f), Result = b.Waits ? 0f : ResultTime * k };
                p.Road = b.From >= 0 && b.From != b.To ? Road(b.From, b.To) : null;
                if (b.Won) { int to = b.To, from = b.From; var l = land; p.Flow = Task.Run(() => l.Flow(to, from)); }
                at = p.End;
                show.Add(p);
                if (!later.ContainsKey(b.To)) later[b.To] = regions[b.To];
            }
        }

        /// <summary>Ends the show: every town takes its last look at once.</summary>
        public void EndShow()
        {
            foreach (var p in show) { if (p.Beat.Waits) waiting[p.Beat.To] = p.Beat.Faction; else waiting.Remove(p.Beat.To); }
            show.Clear(); queued.Clear();
            var ends = new List<KeyValuePair<int, WarRegion>>(later);
            later.Clear();
            foreach (var e in ends) Set(e.Key, e.Value);
            for (int i = 0; i < count; i++) if (turn[i].z < 1f) { turn[i].z = 1f; colours = true; }
            ShowCaption = null; ShowAt = -1;
            redraw = true;
        }

        bool ShowFrame(float dt)
        {
            if (show.Count == 0) return false;
            showTime += dt;
            Playing on = null;
            foreach (var p in show)
            {
                if (showTime < p.Start) break;
                on = p;
                float into = showTime - p.Start - p.March - p.Siege;
                if (p.Beat.Waits || !p.Beat.Won || into < 0f) continue;
                int t = p.Beat.To;
                if (!p.Turned)
                {
                    p.Turned = true;
                    Pour(t, p.Flow.Result);
                    was[t] = now[t]; turn[t].y = turn[t].x;
                    var r = regions[t];
                    bool last = true; bool past = false;
                    foreach (var q in show) { if (ReferenceEquals(q, p)) past = true; else if (past && q.Beat.To == t && q.Beat.Won) last = false; }
                    if (last && later.TryGetValue(t, out var end)) { r = end; later.Remove(t); }
                    else { r.Holder = p.Beat.Faction; r.Fort = 0; r.Unknown = false; }
                    Apply(t, r);
                }
                float z = Mathf.Clamp01(into / Mathf.Max(0.01f, p.Result));
                if (turn[t].z != z) { turn[t].z = z; colours = true; }
            }
            ShowCaption = on != null ? on.Beat.Caption : null;
            ShowAt = on != null ? on.Beat.To : -1;
            if (showTime >= show[show.Count - 1].End) EndShow();
            return true;
        }

        // Puts one region's distances into the flow picture; the others' stay as they are.
        void Pour(int region, byte[] flow)
        {
            if (flowBytes == null) flowBytes = new byte[land.W * land.H];
            for (int i = 0; i < flow.Length; i++) if (flow[i] != 255) flowBytes[i] = flow[i];
            flowTex.LoadRawTextureData(flowBytes); flowTex.Apply(false, false);
            turn[region].z = 0f;
        }

        bool LifeFrame(float time, float dt)
        {
            bool any = ShowFrame(dt);
            for (int i = 0; i < count; i++)
            {
                float b = Mathf.MoveTowards(turn[i].w, regions[i].Blight, dt * 0.5f);
                if (b != turn[i].w) { turn[i].w = b; colours = true; any = true; }
            }
            return any;
        }

        // ---------------- Drawing ----------------

        static Vector3 Along(List<Vector3> line, float share, out Vector3 heading)
        {
            float f = Mathf.Clamp01(share) * (line.Count - 1); int i = Mathf.Min((int)f, line.Count - 2);
            heading = line[i + 1] - line[i]; heading.y = 0f;
            if (heading.sqrMagnitude < 0.0001f) heading = Vector3.forward; heading.Normalize();
            return Vector3.Lerp(line[i], line[i + 1], f - i);
        }

        void Put(Mesh m, Vector3 at, Vector3 heading, float size) { cmd.DrawMesh(m, Matrix4x4.TRS(at, Quaternion.LookRotation(heading), Vector3.one * size), propMat, 0, 0, block); }

        void Smoke(Vector3 at, float size, Color colour)
        {
            colour = colour.linear;
            block.SetVector(ColourId, colour);
            cmd.DrawMesh(puff, Matrix4x4.TRS(at, Quaternion.Euler(0f, at.x * 90f, 0f), new Vector3(size, size * 0.85f, size)), propMat, 0, 4, block);
            block.SetVector(ColourId, Vector4.one);
        }

        // A column of smoke leaning with the wind: puffs that rise, grow and thin out.
        void Column(Vector3 foot, float time, int puffs, float tall, float size, Color colour, float seed)
        {
            for (int k = 0; k < puffs; k++)
            {
                float a = Mathf.Repeat(time * 0.16f + k / (float)puffs + seed, 1f);
                var c = colour; c.a *= Mathf.Sin(Mathf.Min(1f, a * 1.15f) * Mathf.PI);
                Smoke(foot + new Vector3(a * a * tall * 0.55f + Mathf.Sin(a * 9f + seed * 20f) * 0.08f, a * tall, a * 0.2f), size * (0.4f + a * 1.1f), c);
            }
        }

        float ArmySize { get { return Mathf.Lerp(2.5f, 1.1f, Mathf.Clamp01((zoom - 1f) / 2f)); } }

        void DrawLife(float time, bool soft)
        {
            if (soft) DrawSmoke(time); else { DrawArmies(time); /* no ships or trains: nothing on the chart that is not news */ }
        }

        void DrawArmies(float time)
        {
            foreach (var p in show)
            {
                float t = showTime - p.Start;
                if (t < 0f || showTime > p.End) continue;
                Colours(p.Beat.Faction);
                if (t < p.March && p.Road != null)
                    for (int k = 0; k < 4; k++)
                    {
                        float at = t / p.March * 1.08f - k * 0.075f;
                        if (at < 0.02f) continue;
                        var spot = Along(p.Road, Mathf.Min(at, 0.9f), out var h);
                        spot.y += Mathf.Abs(Mathf.Sin(time * 11f + k * 1.3f)) * 0.07f;
                        Put(riders, spot, h, ArmySize);
                    }
                else if (p.Beat.Waits || showTime - p.Start - p.March < p.Siege + (p.Beat.Won ? 0f : p.Result)) Siege(p.Beat.To, time, p.Beat.Waits || t < p.March + p.Siege ? 1f : 1f + (t - p.March - p.Siege) / Mathf.Max(0.01f, p.Result) * 1.6f);
            }
            foreach (var w in waiting)
            {
                bool shown = false; foreach (var p in show) if (p.Beat.To == w.Key) shown = true;
                if (shown) continue;
                Colours(w.Value); Siege(w.Key, time, 1f);
            }
            Colours(-1);
        }

        void Colours(int faction)
        {
            if (faction < 0) { block.SetVector(ColourId, Vector4.one); block.SetTexture(EmblemId, Texture2D.whiteTexture); return; }
            Color c = ((Color)WarTowns.Tint(people[faction])).linear;
            block.SetVector(ColourId, new Vector4(c.r, c.g, c.b, 1f)); block.SetTexture(EmblemId, emblems[faction]);
        }

        // Riders circling a town; thrown back, the ring breaks outwards.
        void Siege(int town, float time, float wide)
        {
            var c = Site(town); float r = (land.Room[town] + 0.5f) * Mathf.Lerp(1.45f, 1f, Mathf.Clamp01(zoom - 1f)) * wide;
            for (int k = 0; k < 6; k++)
            {
                float a = k * Mathf.PI / 3f - (low ? 0f : time * 1.5f);
                Put(riders, c + new Vector3(Mathf.Cos(a) * r, 0.02f, Mathf.Sin(a) * r), new Vector3(Mathf.Sin(a), 0f, -Mathf.Cos(a)), ArmySize * 0.8f);
            }
        }

        void DrawTraffic(float time)
        {
            for (int k = 0; k < lanes.Count; k++)
            {
                var line = lanes[k].Line;
                float trip = Mathf.PingPong(time * 0.22f / line.Count * 3f + k * 0.37f, 1f), next = Mathf.PingPong((time + 0.1f) * 0.22f / line.Count * 3f + k * 0.37f, 1f);
                var at = Along(line, trip, out var h);
                if (land.CoastAt(land.Point(at).x, land.Point(at).y) > -2f) continue; // tied up behind the headland
                at.y = 0.02f + Mathf.Sin(time * 1.3f + k) * 0.03f;
                Put(ship, at, next >= trip ? h : -h, 1.25f);
            }
            var rail = Railway();
            if (rail != null)
                for (int k = 0; k < 4; k++)
                {
                    float run = Mathf.Repeat(time * 0.055f, 1.25f) - k * 0.65f / rail.Count * 3.2f;
                    if (run < 0.03f || run > 0.97f) continue;
                    Put(k == 0 ? engine : wagon, Along(rail, run, out var h), h, 1.1f);
                }
            for (int f = 0; f < 3; f++)
            {
                float a = time * (0.05f + f * 0.013f) + f * 2.1f;
                var c = new Vector3(Mathf.Cos(a) * (26f + f * 8f), 5.2f + f, Mathf.Sin(a * 1.3f) * (16f + f * 5f));
                var h = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a * 1.3f) * 0.8f);
                h = h.sqrMagnitude > 1e-4f ? h.normalized : Vector3.forward; var s = new Vector3(-h.z, 0f, h.x);
                for (int k = -2; k <= 2; k++)
                    cmd.DrawMesh(bird, Matrix4x4.TRS(c - h * Mathf.Abs(k) * 0.5f + s * k * 0.55f, Quaternion.LookRotation(h), new Vector3(0.8f, 0.8f * Mathf.Sin(time * 7f + k * 1.7f + f), 0.8f)), propMat, 0, 0, block);
            }
        }

        // The longest road over land between two towns of one nation, the player's first.
        List<Vector3> Railway()
        {
            List<Vector3> best = null; int most = 8;
            foreach (var r in scenery.Roads)
            {
                int h = regions[r.A].Holder;
                if (r.ByWater || h < 0 || h != regions[r.B].Holder) continue;
                int worth = r.Line.Count + (h == player ? 100 : 0);
                if (worth > most) { most = worth; best = r.Line; }
            }
            return best;
        }

        void DrawSmoke(float time)
        {
            if (scenery.Volcano != Vector3.zero) Column(scenery.Volcano + Vector3.up * 1.6f, time, low ? 3 : 7, 3.4f, 0.75f, new Color(0.30f, 0.27f, 0.27f, 0.55f), 0.1f);
            for (int i = 0; i < count; i++)
            {
                if (threatened[i]) { for (int k = 0; k < 2; k++) Column(Site(i) + new Vector3(k == 0 ? -0.8f : 0.9f, 0.1f, k == 0 ? -0.3f : 0.4f), time + k * 3f, low ? 2 : 5, 2.6f, 0.5f, new Color(0.18f, 0.15f, 0.15f, 0.6f), i * 0.13f + k * 0.4f); continue; }
                if (low || !regions[i].Capital || regions[i].Holder < 0) continue;
                Column(Site(i) + new Vector3(0.3f, 0.9f, 0.1f), time, 3, 1.4f, 0.2f, new Color(0.85f, 0.83f, 0.8f, 0.4f), i * 0.17f);
            }
            foreach (var p in show)
            {
                float t = showTime - p.Start;
                if (t < 0f || showTime > p.End) continue;
                if (t < p.March && p.Road != null) for (int k = 1; k < 5; k++) { float at = t / p.March - k * 0.07f; if (at > 0f) Smoke(Along(p.Road, at * 0.9f, out _) + Vector3.up * 0.15f, 0.35f + k * 0.1f, new Color(0.80f, 0.70f, 0.52f, 0.45f - k * 0.07f)); }
                else Column(Site(p.Beat.To), time * 3f, 5, 2.2f, 0.6f, new Color(0.20f, 0.16f, 0.14f, 0.65f), 0.3f);
            }
        }
    }
}
