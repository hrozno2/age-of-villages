using System;
using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    [Serializable]
    public sealed class HeroTip
    {
        public string id, role, fights, town, enemy;
    }

    [Serializable]
    public sealed class MapBlurb
    {
        public string layout, title, line;
        public List<string> special;
    }

    [Serializable]
    public sealed class TutorialStep
    {
        public string id, title, body, target, done;
    }

    /// <summary>
    /// The menus' words as data (Menu/Resources/menu.json and tutorial.json): a tip per hero id with a fallback for
    /// heroes added later, a blurb per map, and the tutorial's steps.
    /// </summary>
    [Serializable]
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class MenuText
    {
        public List<HeroTip> heroes = new List<HeroTip>();
        public HeroTip fallback = new HeroTip();
        public List<MapBlurb> maps = new List<MapBlurb>();

        static MenuText loaded;

        public static MenuText Load()
        {
            if (loaded != null) return loaded;
            var asset = Resources.Load<TextAsset>("menu");
            loaded = asset != null ? JsonUtility.FromJson<MenuText>(asset.text) : new MenuText();
            if (loaded.fallback == null) loaded.fallback = new HeroTip { role = "Hero", fights = "", town = "", enemy = "" };
            return loaded;
        }

        /// <summary>The tip for this hero id, or the fallback (with the def's role when it has one).</summary>
        public HeroTip Tip(string heroId, string defRole)
        {
            foreach (var t in heroes) if (t.id == heroId) return t;
            return new HeroTip
            {
                id = heroId,
                role = string.IsNullOrEmpty(defRole) ? fallback.role : char.ToUpperInvariant(defRole[0]) + defRole.Substring(1),
                fights = fallback.fights, town = fallback.town, enemy = fallback.enemy,
            };
        }

        public MapBlurb Map(MapLayout layout)
        {
            foreach (var m in maps) if (m.layout == layout.ToString()) return m;
            var info = MapCatalog.Info(layout); // maps round: the family's words
            if (info != null) return new MapBlurb { layout = layout.ToString(), title = info.Name, line = info.Line, special = new List<string>(info.Chips) };
            return new MapBlurb { layout = layout.ToString(), title = layout.ToString(), line = "", special = new List<string>() };
        }

        [Serializable]
        sealed class StepList { public List<TutorialStep> steps = new List<TutorialStep>(); }

        public static List<TutorialStep> TutorialSteps()
        {
            var asset = Resources.Load<TextAsset>("tutorial");
            if (asset == null) return new List<TutorialStep>();
            return JsonUtility.FromJson<StepList>(asset.text).steps ?? new List<TutorialStep>();
        }
    }
}
