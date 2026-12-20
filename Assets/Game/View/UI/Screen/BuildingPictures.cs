using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The build cards' pictures: each building's own model in the player's people and colours, photographed once when
    /// the match loads, one a frame, into one texture. Nothing is drawn for them after that. Where nothing can be drawn
    /// (no graphics device) the cards keep their drawn icons.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class BuildingPictures
    {
        public const string PictureClass = "build-picture", CardClass = "build-button--pictured";
        const int Width = 192, Height = 128, Columns = 8;
        const float Fov = 26f;
        // Far under the map, where no camera looks.
        static readonly Vector3 Studio = new Vector3(20f, -300f, 20f);
        static readonly Color Dusk = new Color(0.20f, 0.24f, 0.25f, 1f);

        struct Job { public string Id; public VisualElement Card; public int Cell; }

        static readonly List<Job> jobs = new List<Job>();
        static int next, rows, owner;
        static string skin;
        static RenderTexture atlas, cell;
        static Camera camera;
        static Mesh ground;

        /// <summary>How many pictures are still to be taken (tests).</summary>
        public static int Left { get { return jobs.Count - next; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Clear(); }

        /// <summary>Starts over for a new match: whose buildings, in which faction's skin.</summary>
        public static void Begin(int forOwner, string forSkin)
        {
            Clear();
            owner = forOwner;
            skin = forSkin;
        }

        static void Clear()
        {
            jobs.Clear();
            next = 0;
            Drop(ref atlas); Drop(ref cell);
            if (camera != null) Object.Destroy(camera.gameObject);
            camera = null;
        }

        static void Drop(ref RenderTexture t)
        {
            if (t != null) { t.Release(); Object.Destroy(t); }
            t = null;
        }

        /// <summary>This card shows this building's model as soon as it has been taken.</summary>
        public static void Ask(string id, VisualElement card)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            jobs.Add(new Job { Id = id, Card = card, Cell = jobs.Count });
        }

        /// <summary>Takes the next picture, if one is left; called once a frame.</summary>
        public static void Step()
        {
            if (jobs.Count == 0) return;
            if (atlas != null && !atlas.IsCreated()) { Drop(ref atlas); next = 0; } // the graphics device was lost
            if (next >= jobs.Count) return;
            if (atlas == null) Open();
            var job = jobs[next++];
            try { Take(job); }
            catch (System.Exception e) { Debug.LogWarning("No picture of " + job.Id + ": " + e.Message); }
            if (next < jobs.Count) return;
            Drop(ref cell);
            if (camera != null) Object.Destroy(camera.gameObject);
            camera = null;
        }

        static void Open()
        {
            rows = (jobs.Count + Columns - 1) / Columns;
            atlas = new RenderTexture(Width * Columns, Height * rows, 0, RenderTextureFormat.ARGB32) { name = "Building pictures", filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
            atlas.Create();
            Drop(ref cell);
            cell = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { name = "Building picture", hideFlags = HideFlags.DontSave };
            cell.Create();
            if (camera != null) return;
            var go = new GameObject("Building pictures") { hideFlags = HideFlags.DontSave };
            camera = go.AddComponent<Camera>();
            camera.enabled = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Dusk;
            camera.fieldOfView = Fov;
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 60f;
            camera.allowMSAA = false;
            camera.allowHDR = false;
            camera.targetTexture = cell;
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            data.renderShadows = false;
        }

        static void Take(Job job)
        {
            var model = PlaceholderModels.Building(job.Id, owner, skin);
            var floor = new GameObject("Ground");
            try
            {
                model.transform.position = Studio;
                var parts = model.GetComponent<ModelParts>();
                if (ground == null)
                {
                    var kit = new MeshKit();
                    kit.Block(new Vector3(0f, -0.1f, 0f), new Vector3(1f, 0.1f, 1f), Swatch.Dirt, Swatch.Dirt);
                    ground = kit.ToMesh("Picture ground");
                    ground.hideFlags = HideFlags.DontSave;
                }
                floor.transform.position = Studio;
                floor.transform.localScale = new Vector3(parts.Footprint.x + 0.5f, 1f, parts.Footprint.y + 0.5f);
                floor.AddComponent<MeshFilter>().sharedMesh = ground;
                floor.AddComponent<MeshRenderer>().sharedMaterial = ViewArt.Require().ModelMaterial;

                // Three quarters from the front, as the town is seen in play but lower; the whole model in the frame.
                float tall = parts.Height, wide = Mathf.Max(parts.Footprint.x, parts.Footprint.y);
                float half = Mathf.Max(tall * 0.62f, wide * 0.56f) + 0.15f;
                var turn = Quaternion.Euler(30f, 24f, 0f);
                float away = half / Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad);
                camera.transform.rotation = turn;
                camera.transform.position = Studio + Vector3.up * tall * 0.42f - turn * Vector3.forward * away;
                camera.Render();
                Graphics.CopyTexture(cell, 0, 0, 0, 0, Width, Height, atlas, 0, 0, job.Cell % Columns * Width, job.Cell / Columns * Height);
            }
            finally { Remove(model); Remove(floor); }

            var picture = job.Card.Q<Image>(className: PictureClass);
            if (picture == null)
            {
                picture = new Image { pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.ScaleAndCrop };
                picture.AddToClassList(PictureClass);
                job.Card.Insert(0, picture);
                job.Card.AddToClassList(CardClass);
            }
            picture.image = atlas;
            picture.uv = new Rect(job.Cell % Columns / (float)Columns, job.Cell / Columns / (float)rows, 1f / Columns, 1f / rows);
        }

        // Off at once (no later camera sees it), gone at the end of the frame.
        static void Remove(GameObject go) { go.SetActive(false); Object.Destroy(go); }
    }
}
