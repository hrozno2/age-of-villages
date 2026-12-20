using System.IO;
using AgeOfVillages.View;
using UnityEditor;
using UnityEngine;

namespace AgeOfVillages.EditorTools
{
    /// <summary>
    /// Photographs into the model shader's surface layers. Takes a folder of square images named by layer
    /// (<see cref="SurfaceLayer"/>): Planks_color, Planks_normal (OpenGL, green up), Planks_rough, Planks_ao; png or jpg. Colour is
    /// needed, the rest is filled in. The grain of planks and bark runs left to right; shingles and tin run up the picture.
    /// A picture should show about 1.6 units (2.8 m) of the surface. Writes the two packed pictures a layer needs to
    /// Resources/Surfaces; the folder itself stays outside Assets. From the command line: -executeMethod
    /// AgeOfVillages.EditorTools.SurfacePacker.FromEnvironment with AOV_SURFACES=folder.
    /// </summary>
    public static class SurfacePacker
    {
        const string Out = "Assets/Game/View/Art/Shaders/Resources/Surfaces";

        [MenuItem("Age of Villages/Pack Surface Photos...")]
        static void Pick()
        {
            string from = EditorUtility.OpenFolderPanel("Folder of images named by layer", "", "");
            if (!string.IsNullOrEmpty(from)) Pack(from);
        }

        public static void FromEnvironment() { Pack(System.Environment.GetEnvironmentVariable("AOV_SURFACES")); }

        public static int Pack(string from)
        {
            Directory.CreateDirectory(Out);
            int done = 0;
            for (int i = 0; i < SurfaceLayers.Count; i++)
            {
                string name = ((SurfaceLayer)i).ToString();
                var color = Read(from, name + "_color", false);
                if (color == null) continue;
                var normal = Read(from, name + "_normal", true); var rough = Read(from, name + "_rough", true); var ao = Read(from, name + "_ao", true);
                const int size = SurfaceLayers.PhotoSize;
                var c = new Color[size * size];
                double sum = 0;
                for (int k = 0; k < c.Length; k++) { c[k] = At(color, k, size).linear; sum += (c[k].r + c[k].g + c[k].b) / 3f; }
                float even = (float)(0.5 * c.Length / System.Math.Max(1e-3, sum));
                // The swatch gives the hue: keep only how the photograph strays from its own mean colour.
                var mean = Vector3.zero;
                foreach (var p in c) mean += new Vector3(p.r, p.g, p.b);
                mean /= c.Length;
                float grey = (mean.x + mean.y + mean.z) / 3f;
                var tone = new Color[c.Length]; var bump = new Color[c.Length];
                for (int k = 0; k < c.Length; k++)
                {
                    var t = new Color(c[k].r * even * grey / Mathf.Max(0.01f, mean.x), c[k].g * even * grey / Mathf.Max(0.01f, mean.y), c[k].b * even * grey / Mathf.Max(0.01f, mean.z)).gamma;
                    t.a = rough != null ? 1f - At(rough, k, size).r : 0.2f;
                    tone[k] = t;
                    var n = normal != null ? At(normal, k, size) : new Color(0.5f, 0.5f, 1f);
                    bump[k] = new Color(ao != null ? At(ao, k, size).r : 1f, n.g, 0.5f, n.r);
                }
                Write(name + "_tone", tone, size, true); Write(name + "_bump", bump, size, false);
                foreach (var t in new[] { color, normal, rough, ao }) if (t != null) Object.DestroyImmediate(t);
                done++;
            }
            AssetDatabase.Refresh();
            Debug.Log("Surface photos packed: " + done + " layers, into " + Out);
            return done;
        }

        static Color At(Texture2D t, int k, int size) { return t.GetPixelBilinear((k % size + 0.5f) / size, (k / size + 0.5f) / size); }

        static Texture2D Read(string folder, string name, bool linear)
        {
            foreach (var ext in new[] { ".png", ".jpg", ".jpeg" })
            {
                string path = Path.Combine(folder, name + ext);
                if (!File.Exists(path)) continue;
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, true, linear) { wrapMode = TextureWrapMode.Repeat };
                if (t.LoadImage(File.ReadAllBytes(path))) return t;
            }
            return null;
        }

        static void Write(string name, Color[] px, int size, bool srgb)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false, !srgb);
            t.SetPixels(px); t.Apply();
            string path = Out + "/" + name + ".png";
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
        }
    }

    /// <summary>Every picture in Resources/Surfaces comes in as the texture array wants it, so the copy at start needs no work.</summary>
    public sealed class SurfaceImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("/Resources/Surfaces/")) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = assetPath.Contains("_tone");
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.maxTextureSize = SurfaceLayers.PhotoSize;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            { name = "Standalone", overridden = true, maxTextureSize = SurfaceLayers.PhotoSize, format = TextureImporterFormat.DXT5 });
        }
    }
}
