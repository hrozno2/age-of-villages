using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The world-space marks over a hero: a health bar with the level as a small number on a dark plate at its left end.
    /// Both face the camera. The bar has a dark frame, the team-coloured fill, tick marks every 250 health so blocks of health read at a glance, and a pale chip
    /// behind the fill that shows health just lost and drains after it. The marks grow a little as the camera pulls
    /// back, so they stay readable at any zoom. Only the hero's view gets one; UnitViews feeds it the hero's level and
    /// health every tick.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class HeroBars : MonoBehaviour
    {
        const float BarWidth = 1.1f, PlateWidth = 0.23f;
        const int HpPerTick = 250;

        Transform bars, fill, chip, label, plate, ticks, mana;
        MeshFilter tickFilter;
        TextMesh text;
        float lastFill = -1f, height, chipFill = 1f, chipHold;
        int stack, shownTicks = -1;
        Camera cam;

        /// <summary>How many rows the marks are lifted to clear other heroes' marks (0: in place).</summary>
        public int StackRow { get { return stack; } }

        /// <summary>What the plate says: the level, e.g. "3".</summary>
        public string LevelText { get { return text != null ? text.text : ""; } }

        /// <summary>How much of the bar is filled, 0..1: Hp / MaxHp.</summary>
        public float Fill { get; private set; }

        /// <summary>How much of the bar the pale chip of recent damage covers, 0..1 (at least <see cref="Fill"/>).</summary>
        public float Chip { get { return chipFill; } }

        public static HeroBars Attach(UnitView view)
        {
            var go = new GameObject("Hero bars");
            go.transform.SetParent(view.transform, false);
            var bars = go.AddComponent<HeroBars>();
            bars.Build(view.Parts.Height, view.Owner);
            return bars;
        }

        void Build(float height, int owner)
        {
            this.height = height;
            var material = ViewArt.Require().FigureMaterial;
            bars = new GameObject("Bar").transform;
            bars.SetParent(transform, false);
            bars.localScale = new Vector3(BarWidth, 1f, 1f);
            AddMesh("Back", bars, PlaceholderModels.HeroBarMesh(0), material);
            chip = AddMesh("Chip", bars, PlaceholderModels.HeroBarChip(), material);
            fill = AddMesh("Fill", bars, PlaceholderModels.HeroBarFill(owner), material);
            ticks = AddMesh("Ticks", bars, PlaceholderModels.HeroBarTicks(1), material);
            tickFilter = ticks.GetComponent<MeshFilter>();

            plate = AddMesh("Level plate", transform, PlaceholderModels.HeroBarMesh(0), material);
            var labelGo = new GameObject("Level") { layer = MarkNeeds.Layer };
            labelGo.transform.SetParent(transform, false);
            label = labelGo.transform;
            text = labelGo.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.font = font;
            text.GetComponent<MeshRenderer>().sharedMaterial = LabelMaterial(font);
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.characterSize = 0.05f;
            text.fontSize = 48;
            text.fontStyle = FontStyle.Bold;
            text.color = new Color(1f, 0.95f, 0.8f);
            text.text = "1";
            Place();
        }

        static Material labelMaterial;

        // wiring: the font's own material draws through hills, trees and buildings, so a hero out of sight left a stray
        // number floating over the scene; this copy tests depth like the rest of the world.
        internal static Material LabelMaterial(Font font)
        {
            if (labelMaterial != null) return labelMaterial;
            labelMaterial = new Material(font.material) { name = "Hero level label" };
            labelMaterial.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.LessEqual);
            return labelMaterial;
        }

        static Transform AddMesh(string name, Transform parent, Mesh mesh, Material material)
        {
            var go = new GameObject(name) { layer = MarkNeeds.Layer };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        /// <summary>Called per tick with the hero's current numbers.</summary>
        public void Refresh(int level, int hp, int maxHp)
        {
            if (level != shownLevel)
            {
                if (shownLevel > 0) levelAt = ViewClock.Time;
                shownLevel = level;
                text.text = level.ToString();
            }
            int wantTicks = Mathf.Clamp(maxHp / HpPerTick, 1, 16);
            if (wantTicks != shownTicks)
            {
                shownTicks = wantTicks;
                tickFilter.sharedMesh = PlaceholderModels.HeroBarTicks(wantTicks);
            }
            Fill = maxHp > 0 ? Mathf.Clamp01(hp / (float)maxHp) : 0f;
            if (Fill == lastFill) return;
            if (Fill < lastFill) chipHold = ViewClock.Time + 0.35f;
            if (Fill > chipFill || lastFill < 0f) chipFill = Fill;
            lastFill = Fill;
            fill.localScale = new Vector3(Mathf.Max(Fill, 0.0001f), 1f, 1f);
        }

        int shownLevel = -1;
        float levelAt = -1f;

        /// <summary>The core game: the hero's mana, 0..1, as a thin blue bar under the health.</summary>
        public void SetMana(float share)
        {
            if (mana == null) { mana = AddMesh("Mana", bars, PlaceholderModels.HeroManaBar(), ViewArt.Require().FigureMaterial); }
            mana.localScale = new Vector3(Mathf.Max(share, 0.0001f), 1f, 1f);
        }

        /// <summary>QA 2: lifts the bar and its number by rows so stacked heroes' marks do not overlap.</summary>
        public void Stack(int row)
        {
            if (row == stack || bars == null) return;
            stack = row;
            Place();
        }

        void Place()
        {
            float lift = stack * StackStep;
            bars.localPosition = new Vector3(-BarWidth * 0.5f, height + 0.45f + lift, 0f);
            // The plate is the bar's own back mesh (from -0.03 to 1.03 wide, 0.17 tall) made nearly square.
            float plateAt = -BarWidth * 0.5f - 0.03f - PlateWidth;
            plate.localScale = new Vector3(PlateWidth, 1.45f, 1f);
            plate.localPosition = new Vector3(plateAt, height + 0.425f + lift, 0f);
            label.localPosition = new Vector3(plateAt + PlateWidth * 0.5f, height + 0.505f + lift, -0.012f);
            float x = BarWidth * 0.5f + 0.2f;
            for (int i = 0; i < 2; i++)
            {
                if (pips[i] == null || !pips[i].gameObject.activeSelf) continue;
                pips[i].localPosition = new Vector3(x, height + 0.4f + lift, 0f);
                x += 0.27f;
            }
            if (bill != null) bill.localPosition = new Vector3(0f, height + 0.72f + lift, 0f);
        }

        const float StackStep = 0.32f;

        /// <summary>How tall the figure under the marks is now (a hero mounts and gets down).</summary>
        public void SetHeight(float h)
        {
            if (h == height || bars == null) return;
            height = h;
            Place();
        }

        readonly Transform[] pips = new Transform[2];
        int shownPips;

        /// <summary>Which small marks stand beside the bar: 1 fresh powder, 2 a bottle carried, 3 both.</summary>
        public int Pips { get { return shownPips; } }

        /// <summary>Shows what the hero has from the town's buildings: a flame for fresh powder, a bottle for a carried one.</summary>
        public void SetPips(bool powder, bool bottle)
        {
            int want = (powder ? 1 : 0) | (bottle ? 2 : 0);
            if (want == shownPips) return;
            shownPips = want;
            for (int i = 0; i < 2; i++)
            {
                bool on = (want & (1 << i)) != 0;
                if (on && pips[i] == null) pips[i] = AddMesh(i == 0 ? "Powder" : "Bottle", transform, PlaceholderModels.HeroPip(i), ViewArt.Require().FigureMaterial);
                if (pips[i] != null) pips[i].gameObject.SetActive(on);
            }
            Place();
        }

        // House rules: the WANTED bill over a hero with a bounty on it, made the first time one is needed.
        Transform bill;
        static Mesh billMesh;

        /// <summary>Whether the hero wears the Wanted mark.</summary>
        public bool Wanted { get { return bill != null && bill.gameObject.activeSelf; } }

        public void SetWanted(bool on)
        {
            if (on == Wanted) return;
            if (bill == null) BuildBill();
            bill.gameObject.SetActive(on);
            Place();
        }

        void BuildBill()
        {
            if (billMesh == null)
            {
                // Unlit, so the paper stays pale at night: a dark frame, then the paper over it.
                const float w = 0.82f, h = 0.4f, e = 0.045f;
                Color32 frame = new Color32(38, 24, 14, 255), paper = new Color32(240, 222, 178, 255);
                billMesh = new Mesh { name = "Wanted bill" };
                billMesh.vertices = new[]
                {
                    new Vector3(-w, 0, 0), new Vector3(-w, h, 0), new Vector3(w, h, 0), new Vector3(w, 0, 0),
                    new Vector3(-w + e, e, -0.004f), new Vector3(-w + e, h - e, -0.004f), new Vector3(w - e, h - e, -0.004f), new Vector3(w - e, e, -0.004f),
                };
                billMesh.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
                billMesh.colors32 = new[] { frame, frame, frame, frame, paper, paper, paper, paper };
                billMesh.triangles = new[] { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7 };
                billMesh.RecalculateBounds();
            }
            bill = AddMesh("Wanted bill", transform, billMesh, ViewArt.Require().Overlay);
            var go = new GameObject("Wanted") { layer = MarkNeeds.Layer };
            go.transform.SetParent(bill, false);
            go.transform.localPosition = new Vector3(0f, 0.2f, -0.012f);
            var t = go.AddComponent<TextMesh>();
            t.font = text.font;
            var ink = go.GetComponent<MeshRenderer>();
            ink.sharedMaterial = text.GetComponent<MeshRenderer>().sharedMaterial;
            ink.sortingOrder = 1; // over the paper
            t.anchor = TextAnchor.MiddleCenter; t.alignment = TextAlignment.Center;
            t.characterSize = 0.064f; t.fontSize = 48; t.fontStyle = FontStyle.Bold;
            t.color = new Color(0.5f, 0.07f, 0.03f);
            t.text = "WANTED";
            bill.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            if (cam == null) cam = Camera.main;
            if (cam == null) return;
            // Flat to the screen and upright whatever way the hero faces; a little bigger the further the camera is.
            var ct = cam.transform;
            transform.rotation = ct.rotation;
            float dist = Vector3.Distance(ct.position, transform.position);
            float grow = Mathf.Clamp(dist / 20f, 1f, 1.6f);
            float parent = transform.parent != null ? transform.parent.lossyScale.x : 1f;
            transform.localScale = Vector3.one * (grow / Mathf.Max(0.01f, parent));
            label.localScale = Vector3.one * (1f + Mathf.Clamp01(1f - (ViewClock.Time - levelAt) / 0.8f)); // a new level's number jumps
            if (ViewClock.Time > chipHold && chipFill > Fill)
            {
                chipFill = Mathf.MoveTowards(chipFill, Fill, ViewClock.Delta * 0.6f);
                chip.localScale = new Vector3(Mathf.Max(chipFill, 0.0001f), 1f, 1f);
            }
            else if (chipFill <= Fill) chip.localScale = new Vector3(Mathf.Max(Fill, 0.0001f), 1f, 1f);
        }
    }
}
