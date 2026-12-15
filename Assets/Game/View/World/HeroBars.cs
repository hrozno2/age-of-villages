using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The world-space marks over a hero: a level label and a health bar. Both face the camera. Only the hero's view
    /// gets one; UnitViews feeds it the hero's level and health every tick.
    /// </summary>
    public sealed class HeroBars : MonoBehaviour
    {
        const float BarWidth = 1.1f;

        Transform bars, fill;
        TextMesh label;
        float lastFill = -1f, height;
        int stack;

        /// <summary>How many rows the marks are lifted to clear other heroes' marks (0: in place).</summary>
        public int StackRow { get { return stack; } }

        /// <summary>What the label says, e.g. "Lv 3".</summary>
        public string LevelText { get { return label != null ? label.text : ""; } }

        /// <summary>How much of the bar is filled, 0..1: Hp / MaxHp.</summary>
        public float Fill { get; private set; }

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
            var material = ViewArt.Require().ModelMaterial;
            bars = new GameObject("Bar").transform;
            bars.SetParent(transform, false);
            bars.localPosition = new Vector3(-BarWidth * 0.5f, height + 0.45f, 0f);
            bars.localScale = new Vector3(BarWidth, 1f, 1f);
            AddMesh("Back", bars, PlaceholderModels.HeroBarMesh(0), material);
            fill = AddMesh("Fill", bars, PlaceholderModels.HeroBarFill(owner), material);

            var labelGo = new GameObject("Level");
            labelGo.transform.SetParent(transform, false);
            labelGo.transform.localPosition = new Vector3(0f, height + 0.8f, 0f);
            label = labelGo.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.font = font;
            label.GetComponent<MeshRenderer>().sharedMaterial = LabelMaterial(font);
            label.anchor = TextAnchor.LowerCenter;
            label.alignment = TextAlignment.Center;
            label.characterSize = 0.07f;
            label.fontSize = 48;
            label.fontStyle = FontStyle.Bold;
            label.color = new Color(1f, 0.95f, 0.8f);
            label.text = "Lv 1";
        }

        static Material labelMaterial;

        // wiring: the font's own material draws through hills, trees and buildings, so a hero out of sight left a stray
        // "Lv 3" floating over the scene; this copy tests depth like the rest of the world.
        static Material LabelMaterial(Font font)
        {
            if (labelMaterial != null) return labelMaterial;
            labelMaterial = new Material(font.material) { name = "Hero level label" };
            labelMaterial.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.LessEqual);
            return labelMaterial;
        }

        static Transform AddMesh(string name, Transform parent, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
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
            string text = "Lv " + level;
            if (label.text != text) label.text = text;
            Fill = maxHp > 0 ? Mathf.Clamp01(hp / (float)maxHp) : 0f;
            if (Fill == lastFill) return;
            lastFill = Fill;
            fill.localScale = new Vector3(Mathf.Max(Fill, 0.0001f), 1f, 1f);
        }

        /// <summary>QA 2: lifts the bar and label by rows so stacked heroes' marks do not overlap.</summary>
        public void Stack(int row)
        {
            if (row == stack || bars == null) return;
            stack = row;
            float lift = row * StackStep;
            bars.localPosition = new Vector3(-BarWidth * 0.5f, height + 0.45f + lift, 0f);
            label.transform.localPosition = new Vector3(0f, height + 0.8f + lift, 0f);
        }

        const float StackStep = 0.55f;

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            // Flat to the screen and upright whatever way the hero faces.
            transform.rotation = cam.transform.rotation;
        }
    }
}
