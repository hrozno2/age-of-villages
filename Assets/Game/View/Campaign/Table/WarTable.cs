using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace AgeOfVillages.View
{
    /// <summary>What one region looks like on the war table right now.</summary>
    public struct WarRegion
    {
        /// <summary>The holder (a faction's index) or -1.</summary>
        public int Holder;
        public int Fort;
        public bool Capital, Unknown;
        /// <summary>How far the hags' rot has come, 0 to 1.</summary>
        public float Blight;
    }

    /// <summary>
    /// The campaign's war table: the owner's map as a model on a wooden table, drawn by its own camera into a picture
    /// that the map screen shows behind its buttons. No scene objects and no lights are used, so it costs nothing while
    /// it is not on screen. The land is worked out on another thread and handed to the graphics card a piece a frame;
    /// <see cref="Dispose"/> frees all of it. Zoom 1 shows the whole table.
    /// </summary>
    public sealed partial class WarTable : IDisposable
    {
        public const float MaxZoom = 4f;
        const float Fov = 30f, FarPitch = 67f, NearPitch = 58f;

        static WarLand land;
        static readonly object landLock = new object();

        readonly string[] people;
        readonly int player, count;
        readonly Vector2[] rough;
        readonly bool low;
        Task<WarScenery> work;
        WarScenery scenery;
        int uploaded;

        Mesh ground, props, trails, table, clouds, mist, sea, flag, stones, arrowMesh;
        readonly Dictionary<int, Mesh> towns = new Dictionary<int, Mesh>();
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        Texture2D idTex, borderTex, flowTex, shadeTex, seaTex, skinTex, slopeTex;
        Texture2D[] emblems;
        RenderTexture tintRt, edgeRt, picture;
        Material compose, landMat, seaMat, propMat;
        CommandBuffer cmd;
        MaterialPropertyBlock block;

        readonly WarRegion[] regions;
        readonly Vector4[] now = new Vector4[40], was = new Vector4[40], turn = new Vector4[40], look = new Vector4[40];
        readonly float[] lift, lit, veil, reach;
        readonly bool[] veilSet;
        bool colours = true, redraw = true, disposed;

        Vector2 focus, focusTo;
        float zoom = 1f, zoomTo = 1f, aspect = 1.5f, fitDistance = 130f, fitShift, fittedFor = -1f;
        Matrix4x4 view, viewProjection;
        Vector3 eye;

        /// <summary>The finished picture (null until the first one is drawn).</summary>
        public RenderTexture Picture { get { return picture; } }
        public bool Ready { get { return uploaded >= 7; } }
        public float Zoom { get { return zoomTo; } }
        /// <summary>The region under the pointer and the picked one: they stand up from the table.</summary>
        public int Hover = -1, Selected = -1;
        /// <summary>0 day, 1 dusk (the lamps are lit); below zero the table keeps its own slow day.</summary>
        public float Dusk = -1f;
        /// <summary>True while something is easing or the view was touched: labels over it must be placed again.</summary>
        public bool Moved { get; private set; }

        public WarTable(string[] people, int player, Vector2[] percent, int[][] links, int spire, bool low, bool atOnce)
        {
            this.people = people; this.player = player; this.low = low;
            count = percent.Length;
            rough = percent;
            regions = new WarRegion[count];
            lift = new float[count]; lit = new float[count]; veil = new float[count]; reach = new float[count]; veilSet = new bool[count];
            for (int i = 0; i < count; i++) { regions[i].Holder = -1; turn[i] = new Vector4(-1, -1, 1, 0); }
            var asset = Resources.Load<TextAsset>("campaign-land");
            byte[] bytes = asset != null ? asset.bytes : null;
            if (asset != null) Resources.UnloadAsset(asset);
            Func<WarScenery> make = () =>
            {
                WarLand l;
                lock (landLock) l = land ?? (land = new WarLand(bytes));
                return new WarScenery(l, links, spire, !low);
            };
            work = Task.Run(make);
            cmd = new CommandBuffer { name = "War table" };
            block = new MaterialPropertyBlock();
            if (atOnce) Finish();
        }

        /// <summary>Waits for the land and hands all of it over at once (tests, pictures).</summary>
        public void Finish() { while (!Ready && !disposed && work != null) { if (!work.IsCompleted) work.Wait(); if (!Upload()) return; } }

        // ---------------- Building ----------------

        static Shader Find(string name) { var s = Resources.Load<Shader>(name); if (s == null) Debug.LogError("War table: no shader " + name); return s; }

        T Own<T>(T o) where T : UnityEngine.Object { o.hideFlags = HideFlags.HideAndDontSave; owned.Add(o); return o; }

        Texture2D Data(byte[] data, TextureFormat format, FilterMode filter)
        {
            var t = Own(new Texture2D(land.W, land.H, format, false, true) { filterMode = filter, wrapMode = TextureWrapMode.Clamp, name = "War table data" });
            t.LoadRawTextureData(data);
            t.Apply(false, true);
            return t;
        }

        // A picture of the land that is seen at every distance: with its smaller copies.
        Texture2D Fine(byte[] data, bool colour)
        {
            var t = Own(new Texture2D(land.W, land.H, TextureFormat.RGBA32, true, !colour) { filterMode = FilterMode.Trilinear, anisoLevel = 4, wrapMode = TextureWrapMode.Clamp, name = "War table land detail" });
            t.SetPixelData(data, 0);
            t.Apply(true, true);
            return t;
        }

        // One slice of the hand-over; false when there is nothing to hand over yet.
        bool Upload()
        {
            if (work == null || !work.IsCompleted) return false;
            if (work.IsFaulted) { Debug.LogException(work.Exception); work = null; return false; }
            scenery = work.Result;
            switch (uploaded)
            {
                case 0:
                    compose = Own(new Material(Find("WarCompose"))); landMat = Own(new Material(Find("WarLand"))); seaMat = Own(new Material(Find("WarSea"))); propMat = Own(new Material(Find("WarProp")));
                    idTex = Data(land.Region, TextureFormat.R8, FilterMode.Point);
                    borderTex = Data(land.Border, TextureFormat.RGBA32, FilterMode.Point);
                    var still = new byte[land.W * land.H];
                    flowTex = Own(new Texture2D(land.W, land.H, TextureFormat.R8, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "War table flow" });
                    flowTex.LoadRawTextureData(still); flowTex.Apply(false, false);
                    break;
                case 1:
                    shadeTex = Data(scenery.Shade, TextureFormat.R8, FilterMode.Bilinear);
                    seaTex = Data(scenery.SeaDepth, TextureFormat.R8, FilterMode.Bilinear);
                    MakeEmblems();
                    skinTex = Fine(scenery.Skin, true); slopeTex = Fine(scenery.Slope, false);
                    rose = RoseSpot();
                    break;
                case 2: ground = Own(scenery.Ground.ToMesh("War table land")); break;
                case 3: props = Own(scenery.Props.ToMesh("War table scenery")); break;
                case 4: trails = Own(scenery.Trails.ToMesh("War table trails")); table = Own(scenery.Table.ToMesh("War table")); sea = Own(SeaMesh()); break;
                case 5: clouds = Own(scenery.Clouds.ToMesh("War table clouds")); break;
                case 6: mist = Own(scenery.Mist.ToMesh("War table mist")); flag = Own(WarTowns.Flag().ToMesh("War table flag")); stones = Own(WarTowns.Stones().ToMesh("War table stones")); BuildLife(); break;
            }
            uploaded++;
            redraw = true;
            return true;
        }

        void MakeEmblems()
        {
            emblems = new Texture2D[people.Length];
            for (int i = 0; i < people.Length; i++)
            {
                var t = Own(new Texture2D(WarTowns.EmblemSize, WarTowns.EmblemSize, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, name = "War table emblem" });
                t.SetPixels32(WarTowns.Emblem(people[i]));
                t.Apply(true, true);
                emblems[i] = t;
            }
        }

        Vector4 rose;

        // The compass rose goes where the open sea leaves it room, as far south as it can.
        static Vector4 RoseSpot()
        {
            const int need = 54; float best = float.MinValue; var at = new Vector2(land.W * 0.4f, 90f);
            for (int y = 70; y < land.H - 70; y += 6)
                for (int x = 80; x < land.W - 80; x += 6)
                {
                    int c = land.Coast[y * land.W + x];
                    if (c > -need) continue;
                    float score = -y * 1.0f - Mathf.Abs(x - land.W * 0.42f) * 0.5f;
                    if (score > best) { best = score; at = new Vector2(x, y); }
                }
            var w = land.World(at.x, at.y);
            return new Vector4(w.x, w.z, 5.2f, 0f);
        }

        static Mesh SeaMesh()
        {
            float w = land.Width * 0.5f + WarScenery.Margin, d = land.Depth * 0.5f + WarScenery.Margin;
            var m = new Mesh { name = "War table sea" };
            m.vertices = new[] { new Vector3(-w, 0, -d), new Vector3(-w, 0, d), new Vector3(w, 0, d), new Vector3(w, 0, -d) };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            return m;
        }

        Mesh Town(int faction, int fort, bool capital)
        {
            int key = faction * 64 + Mathf.Clamp(fort, 0, 7) * 2 + (capital ? 1 : 0);
            if (!towns.TryGetValue(key, out var m)) towns[key] = m = Own(WarTowns.Town(people[faction], fort, capital).ToMesh("War table town"));
            return m;
        }

        // ---------------- The regions ----------------

        public WarRegion Region(int i) { return regions[i]; }

        /// <summary>Sets how a region looks from now on.</summary>
        public void Set(int i, WarRegion r)
        {
            if (later.ContainsKey(i)) { later[i] = r; return; } // its turn in the show comes first
            foreach (var b in queued) if (b.To == i && b.Won) { later[i] = r; r.Holder = b.Before; break; }
            Apply(i, r);
        }

        void Apply(int i, WarRegion r)
        {
            var o = regions[i];
            if (veilSet[i] && o.Holder == r.Holder && o.Fort == r.Fort && o.Capital == r.Capital && o.Unknown == r.Unknown && Mathf.Approximately(o.Blight, r.Blight)) return;
            regions[i] = r;
            if (!veilSet[i]) { veilSet[i] = true; veil[i] = r.Unknown ? 1f : 0f; turn[i].w = r.Blight; }
            now[i] = Wear(r);
            turn[i] = new Vector4(r.Holder, turn[i].y, turn[i].z, turn[i].w);
            colours = redraw = true;
        }

        /// <summary>Marks a region as one the player can attack this turn (its border breathes), or not.</summary>
        public void InReach(int i, bool on) { float v = on ? 1f : 0f; if (reach[i] != v) { reach[i] = v; redraw = true; } }

        Vector4 Wear(WarRegion r)
        {
            if (r.Holder >= 0) { Color c = ((Color)WarTowns.Tint(people[r.Holder])).linear; return new Vector4(c.r, c.g, c.b, r.Holder == player ? 2f : 1f); }
            return r.Unknown ? new Vector4(0.42f, 0.36f, 0.26f, 3f) : new Vector4(0.80f, 0.68f, 0.47f, 0f);
        }

        /// <summary>Where a region's town stands on the table.</summary>
        public Vector3 Site(int i)
        {
            if (scenery != null) { var s = land.Site(i); s.y += lift[i]; return s; }
            return new Vector3((rough[i].x / 100f - 0.5f) * 102.4f, 0.3f, (0.5f - rough[i].y / 100f) * 72.4f);
        }

        // ---------------- The camera ----------------

        struct Pose { public Vector3 Eye, Target; public float Pitch; }

        Pose At(Vector2 f, float z)
        {
            float near = Mathf.Clamp01((z - 1f) / (MaxZoom - 1f)), pitch = Mathf.Lerp(FarPitch, NearPitch, Mathf.Sqrt(near)), d = fitDistance / z;
            var target = new Vector3(f.x, 0f, f.y + fitShift / z);
            float a = pitch * Mathf.Deg2Rad;
            return new Pose { Target = target, Pitch = pitch, Eye = target + new Vector3(0f, Mathf.Sin(a), -Mathf.Cos(a)) * d };
        }

        static Matrix4x4 ViewOf(Pose p)
        {
            return Matrix4x4.Scale(new Vector3(1, 1, -1)) * Matrix4x4.TRS(p.Eye, Quaternion.Euler(p.Pitch, 0f, 0f), Vector3.one).inverse;
        }

        // The view's middle is the middle of what the panels leave free, so the lens is shifted, not the table.
        Matrix4x4 Lens(float distance)
        {
            var m = Matrix4x4.Perspective(Fov, aspect, Mathf.Max(1f, distance * 0.25f), distance * 2.5f + 60f);
            m.m02 = coverRight; m.m12 = -coverBottom;
            return m;
        }

        // How far back the whole table needs, and how far the view must be shifted for it to sit in the middle.
        void Fit()
        {
            if (Mathf.Abs(aspect - fittedFor) < 0.0005f) return;
            fittedFor = aspect;
            float a = FarPitch * Mathf.Deg2Rad, s = Mathf.Sin(a), c = Mathf.Cos(a), tv = Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad), th = tv * aspect * (1f - coverRight);
            tv *= 1f - coverBottom;
            // The whole chart with its paper edge.
            const float hx = 57.6f, zn = -42.4f, zf = 42.4f;
            float lo = 40f, hi = 600f;
            for (int k = 0; k < 24; k++)
            {
                float d = (lo + hi) * 0.5f, sLo = -30f, sHi = 30f;
                for (int j = 0; j < 20; j++)
                {
                    float shift = (sLo + sHi) * 0.5f, top = (zf - shift) * s / (d + (zf - shift) * c), low2 = (shift - zn) * s / (d - (shift - zn) * c);
                    if (top > low2) sLo = shift; else sHi = shift;
                }
                fitShift = (sLo + sHi) * 0.5f;
                float up = (zf - fitShift) * s / (d + (zf - fitShift) * c), side = hx / (d - (fitShift - zn) * c);
                if (up <= tv && side <= th) hi = d; else lo = d;
            }
            fitDistance = hi;
            redraw = true;
        }

        float coverRight, coverBottom;

        /// <summary>The shares of the picture that lie under the screen's own panels: the chart is fitted into the rest.</summary>
        public void Inset(float right, float bottom)
        {
            if (Mathf.Abs(right - coverRight) < 0.0005f && Mathf.Abs(bottom - coverBottom) < 0.0005f) return;
            coverRight = right; coverBottom = bottom; fittedFor = -1f; redraw = true;
        }

        Vector2 Clamp(Vector2 f, float z)
        {
            float k = 1f - 1f / z;
            return new Vector2(Mathf.Clamp(f.x, -50f * k, 50f * k), Mathf.Clamp(f.y, -36f * k, 36f * k));
        }

        /// <summary>The frame's shape and size in pixels; the picture is made to fit.</summary>
        public void Resize(int w, int h)
        {
            if (w < 8 || h < 8) return;
            aspect = w / (float)h;
            Fit();
            float k = low ? 0.72f : Mathf.Min(1f, 2560f / w);
            w = Mathf.Max(8, Mathf.RoundToInt(w * k)); h = Mathf.Max(8, Mathf.RoundToInt(h * k));
            if (picture != null && picture.width == w && picture.height == h) return;
            Drop(ref picture);
            picture = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            { name = "War table", antiAliasing = low ? 1 : 4, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            picture.Create();
            redraw = true;
        }

        void Drop(ref RenderTexture rt) { if (rt == null) return; rt.Release(); Kill(rt); rt = null; }

        static void Kill(UnityEngine.Object o) { if (o == null) return; if (Application.isPlaying) UnityEngine.Object.Destroy(o); else UnityEngine.Object.DestroyImmediate(o); }

        Vector3 Ray(Pose p, Vector2 at)
        {
            float t = Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad);
            return Quaternion.Euler(p.Pitch, 0f, 0f) * new Vector3((at.x * 2f - 1f + coverRight) * t * aspect, (1f - at.y * 2f - coverBottom) * t, 1f);
        }

        Vector3 OnTable(Pose p, Vector2 at, float y = 0.3f)
        {
            var r = Ray(p, at);
            if (r.y > -0.01f) r.y = -0.01f;
            return p.Eye + r * ((y - p.Eye.y) / r.y);
        }

        /// <summary>The region under a point of the frame (0 to 1, from the top left), or -1.</summary>
        public int Pick(Vector2 at)
        {
            if (scenery == null) return -1;
            int r = land.RegionAt(OnTable(At(focus, zoom), at));
            return r < count ? r : -1;
        }

        /// <summary>Where a point of the table shows in the frame: 0 to 1 from the top left, z above zero in front.</summary>
        public Vector3 Project(Vector3 world)
        {
            var v = view.MultiplyPoint3x4(world);
            float t = Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad), d = Mathf.Max(0.01f, -v.z);
            return new Vector3((v.x / (d * t * aspect) - coverRight) * 0.5f + 0.5f, 0.5f - (v.y / (d * t) + coverBottom) * 0.5f, -v.z);
        }

        /// <summary>How many pixels of a frame this high one unit of the table takes at its middle.</summary>
        public float Scale(float frameHeight) { return frameHeight / (2f * Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad) * fitDistance / zoom); }

        /// <summary>Zooms about a point of the frame, which stays where it is.</summary>
        public void ZoomTo(float z, Vector2 about)
        {
            z = Mathf.Clamp(z, 1f, MaxZoom);
            var before = OnTable(At(focusTo, zoomTo), about);
            zoomTo = z;
            var after = OnTable(At(focusTo, zoomTo), about);
            focusTo = Clamp(focusTo + new Vector2(before.x - after.x, before.z - after.z), zoomTo);
        }

        Vector3 grab;
        public void Grab(Vector2 at) { grab = OnTable(At(focus, zoom), at); zoomTo = zoom; focusTo = focus; }
        public void Drag(Vector2 at)
        {
            var p = OnTable(At(focus, zoom), at);
            focus = focusTo = Clamp(focus + new Vector2(grab.x - p.x, grab.z - p.z), zoom);
            Moved = redraw = true;
        }

        /// <summary>Moves the view by a share of the frame (keys, the screen's edge).</summary>
        public void PanBy(Vector2 share)
        {
            float across = land.Width / zoomTo;
            focusTo = Clamp(focusTo + new Vector2(share.x, -share.y) * across, zoomTo);
            redraw = true;
        }

        /// <summary>Eases the view over to a region (at zoom 1 everything is in view already and it stays put).</summary>
        public void LookAt(int i) { var s = Site(i); focusTo = Clamp(new Vector2(s.x, s.z), zoomTo); }

        /// <summary>Ends all easing at once.</summary>
        public void Settle() { zoom = zoomTo; focus = focusTo; Ease(10f); for (int i = 0; i < count; i++) { veil[i] = regions[i].Unknown ? 1f : 0f; if (turn[i].w != regions[i].Blight) { turn[i].w = regions[i].Blight; colours = true; } } Moved = redraw = true; }

        static float Towards(float a, float b, float dt, float rate) { return Mathf.Abs(a - b) < 0.0015f ? b : Mathf.Lerp(a, b, 1f - Mathf.Exp(-dt * rate)); }

        bool Ease(float dt)
        {
            bool any = false;
            for (int i = 0; i < count; i++)
            {
                float up = 0f, glow = i == Selected ? 0.95f : i == Hover ? 0.16f : 0f, /* seen from above a lift shows nothing; the glow does */ cloud = regions[i].Unknown ? 1f : 0f;
                float a = Towards(lift[i], up, dt, 12f), b = Towards(lit[i], glow, dt, 12f), c = Mathf.MoveTowards(veil[i], cloud, dt * 0.6f);
                if (a != lift[i] || b != lit[i] || c != veil[i]) any = true;
                lift[i] = a; lit[i] = b; veil[i] = c;
            }
            return any;
        }

        // ---------------- The picture ----------------

        static readonly int VpId = Shader.PropertyToID("_WtVP"), EyeId = Shader.PropertyToID("_WtEye"), SunId = Shader.PropertyToID("_WtSun"), TimeId = Shader.PropertyToID("_WtTime"),
            RegionId = Shader.PropertyToID("_WtRegion"), SizeId = Shader.PropertyToID("_WtSize"), NowId = Shader.PropertyToID("_WtNow"), WasId = Shader.PropertyToID("_WtWas"), TurnId = Shader.PropertyToID("_WtTurn"),
            IdId = Shader.PropertyToID("_WtId"), BorderId = Shader.PropertyToID("_WtBorder"), FlowId = Shader.PropertyToID("_WtFlow"), TintId = Shader.PropertyToID("_WtTint"), EdgeId = Shader.PropertyToID("_WtEdge"),
            ShadeId = Shader.PropertyToID("_WtShade"), SeaId = Shader.PropertyToID("_WtSea"), ColourId = Shader.PropertyToID("_WtColour"), ExtraId = Shader.PropertyToID("_WtExtra"), EmblemId = Shader.PropertyToID("_Emblem"),
            SkinId = Shader.PropertyToID("_WtSkin"), SlopeId = Shader.PropertyToID("_WtSlope"), RoseId = Shader.PropertyToID("_WtRose"), UpId = Shader.PropertyToID("_WtUp");

        /// <summary>Moves everything on by <paramref name="dt"/> and draws the picture when it changed (always, above Low graphics).</summary>
        public void Frame(float time, float dt, bool atOnce)
        {
            Moved = redraw; // a drag or a new fit since the last frame: the marks follow the view drawn now
            if (disposed) return;
            if (!Ready && !Upload()) return;
            if (!Ready || picture == null) return;
            if (queued.Count > 0) { var q = new List<Beat>(queued); queued.Clear(); Play(q); }
            if (atOnce) Settle();
            else
            {
                // The middle of the view and the distance ease together, so the point under the pointer stays near it.
                float z = Towards(zoom, zoomTo, dt, 9f);
                var f = new Vector2(Towards(focus.x, focusTo.x, dt, 9f), Towards(focus.y, focusTo.y, dt, 9f));
                if (z != zoom || f != focus) Moved = true;
                zoom = z; focus = f;
                if (Ease(dt)) Moved = true;
            }
            if (LifeFrame(time, dt)) redraw = true;
            if (low && !Moved && !redraw && !colours) return;
            Draw(low ? 3f : time);
            redraw = false;
        }

        RenderTexture ComposeTarget(bool srgb)
        {
            int w = low ? 1024 : 2048, h = low ? 724 : 1448;
            var rt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, srgb ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear)
            { name = "War table colours", useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            rt.Create();
            return rt;
        }

        void Draw(float time)
        {
            var keep = RenderTexture.active;
            var pose = At(focus, zoom);
            view = ViewOf(pose); eye = pose.Eye;
            float distance = (pose.Eye - pose.Target).magnitude;
            viewProjection = GL.GetGPUProjectionMatrix(Lens(distance), true) * view;
            float dusk = Dusk >= 0f ? Dusk : low ? 0f : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Sin(time * 0.026f - 0.9f) * 2.2f - 1.1f));
            float breath = low ? 0.10f : 0.10f + 0.08f * Mathf.Sin(time * 2.6f);
            for (int i = 0; i < count; i++) look[i] = new Vector4(lift[i], turn[i].w, veil[i], lit[i] + reach[i] * breath);

            cmd.Clear();
            cmd.SetGlobalMatrix(VpId, viewProjection);
            cmd.SetGlobalVector(EyeId, new Vector4(eye.x, eye.y, eye.z, (zoom - 1f) / (MaxZoom - 1f)));
            cmd.SetGlobalVector(SunId, new Vector4(WarScenery.Sun.x, WarScenery.Sun.y, WarScenery.Sun.z, dusk));
            cmd.SetGlobalFloat(TimeId, time);
            cmd.SetGlobalVector(SizeId, new Vector4(land.Width, land.Depth, land.W, land.H));
            cmd.SetGlobalVectorArray(RegionId, look);
            cmd.SetGlobalTexture(IdId, idTex); cmd.SetGlobalTexture(ShadeId, shadeTex); cmd.SetGlobalTexture(SeaId, seaTex);
            cmd.SetGlobalTexture(SkinId, skinTex); cmd.SetGlobalTexture(SlopeId, slopeTex); cmd.SetGlobalVector(RoseId, rose);
            float tilt = pose.Pitch * Mathf.Deg2Rad; cmd.SetGlobalVector(UpId, new Vector4(0f, Mathf.Cos(tilt), Mathf.Sin(tilt), 0f));
            if (colours || tintRt == null || !tintRt.IsCreated())
            {
                if (tintRt == null || !tintRt.IsCreated()) { Drop(ref tintRt); Drop(ref edgeRt); tintRt = ComposeTarget(true); edgeRt = ComposeTarget(false); }
                cmd.SetGlobalVectorArray(NowId, now); cmd.SetGlobalVectorArray(WasId, was); cmd.SetGlobalVectorArray(TurnId, turn);
                cmd.SetGlobalTexture(BorderId, borderTex); cmd.SetGlobalTexture(FlowId, flowTex);
                cmd.SetRenderTarget(tintRt, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store); cmd.DrawProcedural(Matrix4x4.identity, compose, 0, MeshTopology.Triangles, 3);
                cmd.SetRenderTarget(edgeRt, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store); cmd.DrawProcedural(Matrix4x4.identity, compose, 1, MeshTopology.Triangles, 3);
                cmd.GenerateMips(tintRt); cmd.GenerateMips(edgeRt);
                colours = false;
            }
            cmd.SetGlobalTexture(TintId, tintRt); cmd.SetGlobalTexture(EdgeId, edgeRt);

            cmd.SetRenderTarget(picture);
            cmd.ClearRenderTarget(true, true, new Color(0.04f, 0.025f, 0.015f, 1f));
            block.Clear();
            block.SetVector(ColourId, Vector4.one); block.SetVector(ExtraId, new Vector4(1f, 0f, 0f, 0f)); block.SetTexture(EmblemId, Texture2D.whiteTexture);
            var here = Matrix4x4.identity;
            cmd.DrawMesh(table, here, propMat, 0, 0, block);
            cmd.DrawMesh(ground, here, landMat, 0, 0);
            cmd.DrawMesh(props, here, propMat, 0, 0, block);
            DrawTowns();
            DrawLife(time, false);
            cmd.DrawMesh(sea, here, seaMat, 0, 0);
            cmd.DrawMesh(trails, here, propMat, 0, 3, block);
            cmd.DrawMesh(mist, here, propMat, 0, 2, block);
            if (arrowMesh != null) cmd.DrawMesh(arrowMesh, here, propMat, 0, 3, block);
            DrawLife(time, true);
            Graphics.ExecuteCommandBuffer(cmd);
            RenderTexture.active = keep;
        }

        /// <summary>How tall the flags stand now: larger when the table is seen from afar, so a people is told by its emblem.</summary>
        float FlagSize { get { return Mathf.Lerp(1.5f, 0.85f, Mathf.Clamp01((zoom - 1f) / 2.2f)); } }

        /// <summary>From afar only capitals fly a flag, so a big nation is not a forest of them; close up every held town does.</summary>
        bool Flies(int i) { return regions[i].Holder >= 0 && !regions[i].Unknown; }

        void DrawTowns()
        {
            float grow = Mathf.Lerp(1.45f, 1f, Mathf.Clamp01((zoom - 1f) / 1.6f));
            for (int i = 0; i < count; i++)
            {
                var r = regions[i];
                if (r.Unknown) continue;
                var at = Site(i);
                block.SetVector(ExtraId, new Vector4(1f, 0f, 0f, 0f));
                // One small town a region, all of a size (a capital a little bigger), with one flag.
                if (r.Holder < 0) { cmd.DrawMesh(stones, Matrix4x4.TRS(at, Quaternion.identity, Vector3.one * (1.1f * grow)), propMat, 0, 0, block); continue; }
                float s = TownSize(i);
                cmd.DrawMesh(Town(r.Holder, Mathf.Min(r.Fort, 1), r.Capital), Matrix4x4.TRS(at, Quaternion.identity, Vector3.one * s), propMat, 0, 0, block);
                Color c = ((Color)WarTowns.Tint(people[r.Holder])).linear;
                block.SetVector(ColourId, new Vector4(c.r, c.g, c.b, 1f)); block.SetTexture(EmblemId, emblems[r.Holder]);
                float f = FlagSize * (r.Capital ? 1.25f : 1f);
                if (Flies(i)) cmd.DrawMesh(flag, Matrix4x4.TRS(at + new Vector3(0.1f * s, 0f, 0.35f * s), Quaternion.identity, Vector3.one * f), propMat, 0, 0, block);
                block.SetVector(ColourId, Vector4.one);
            }
        }

        /// <summary>The top of a region's flag, for marks that hang there.</summary>
        /// <summary>The cloth of a region's flag in the picture, as shares of it; empty when the region flies none.</summary>
        public Rect FlagBox(int i)
        {
            var r = regions[i];
            if (!Flies(i)) return default;
            float s = TownSize(i), f = FlagSize * (r.Capital ? 1.25f : 1f);
            var foot = Site(i) + new Vector3(0.1f * s, 0f, 0.35f * s);
            Vector2 a = Project(foot + new Vector3(0f, 2.46f * f, 0f)), b = Project(foot + new Vector3(1.82f * f, 2.46f * f, 0f)), c = Project(foot + new Vector3(0f, 1.26f * f, 0f));
            return Rect.MinMaxRect(Mathf.Min(a.x, c.x), Mathf.Min(a.y, b.y), b.x, c.y);
        }

        float TownSize(int i) { var r = regions[i]; return (r.Capital ? 2.3f : 1.85f) * Mathf.Lerp(1.4f, 1f, Mathf.Clamp01((zoom - 1f) / 1.6f)); }

        public Vector3 FlagTop(int i) { return Site(i) + new Vector3(0f, 2.6f * FlagSize * (regions[i].Capital ? 1.25f : 1f), 0f); }

        // ---------------- Arrows ----------------

        public struct Arrow { public int From, To; public Color32 Colour; public float Width; }

        /// <summary>Lays these arrows along the trails (all at once, replacing the ones before).</summary>
        public void SetArrows(List<Arrow> list)
        {
            redraw = true;
            if (arrowMesh != null) { owned.Remove(arrowMesh); Kill(arrowMesh); arrowMesh = null; }
            if (list == null || list.Count == 0 || scenery == null) return;
            var m = new TableMesh { Grounding = 0f, Kind = 3f };
            foreach (var a in list) Lay(m, a);
            if (m.Vertices > 0) arrowMesh = Own(m.ToMesh("War table arrows"));
        }

        /// <summary>The trail between two regions as points from the first to the second; a straight line when no trail joins them.</summary>
        public List<Vector3> Road(int from, int to)
        {
            var line = new List<Vector3>();
            foreach (var r in scenery.Roads)
            {
                if (r.A == from && r.B == to) { line.AddRange(r.Line); return line; }
                if (r.A == to && r.B == from) { line.AddRange(r.Line); line.Reverse(); return line; }
            }
            for (int k = 0; k <= 12; k++) line.Add(Vector3.Lerp(Site(from), Site(to), k / 12f) + Vector3.up * 0.1f);
            return line;
        }

        void Lay(TableMesh m, Arrow a)
        {
            if (a.From < 0 || a.To < 0 || a.From == a.To) return;
            var road = Road(a.From, a.To);
            float total = 0f; for (int i = 1; i < road.Count; i++) total += Vector3.Distance(road[i], road[i - 1]);
            float skip = Mathf.Min(1.5f, total * 0.2f), end = total - Mathf.Min(1.9f, total * 0.24f), head = Mathf.Min(1.5f, total * 0.28f) * (a.Width / 0.8f);
            var line = new List<Vector3>(); float run = 0f;
            for (int i = 0; i < road.Count; i++)
            {
                if (i > 0) run += Vector3.Distance(road[i], road[i - 1]);
                if (run < skip || run > end - head) continue;
                var p = road[i]; p.y += 0.25f + Mathf.Sin(run / total * Mathf.PI) * Mathf.Min(1.1f, total * 0.1f);
                line.Add(p);
            }
            if (line.Count < 2) return;
            m.Ribbon(line, a.Width, a.Colour);
            var tip = line[line.Count - 1]; var dir = tip - line[line.Count - 2]; dir.y = 0f; dir.Normalize();
            var side = new Vector3(-dir.z, 0f, dir.x) * a.Width * 1.25f;
            m.At(Vector3.zero); m.Pointer(tip - side, tip + dir * head, tip + side, a.Colour, end);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            Drop(ref picture); Drop(ref tintRt); Drop(ref edgeRt);
            foreach (var o in owned) Kill(o);
            owned.Clear(); towns.Clear();
            arrowMesh = null; scenery = null; work = null;
            cmd.Release();
        }
    }
}
