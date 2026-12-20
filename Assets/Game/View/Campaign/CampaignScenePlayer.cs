using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// One spoken campaign scene, full screen over the map: a painted place that drifts slowly, two painted speakers
    /// (the one talking bright, the other dimmed), and the line typed out in a leather box. A click, Space, Enter or
    /// the pad's south button finishes the line, then goes on; Esc or Skip ends the scene.
    /// </summary>
    public sealed class CampaignScenePlayer : VisualElement
    {
        const float LettersPerSecond = 46f;

        /// <summary>The scene on screen, so the menu's keys go to it.</summary>
        public static CampaignScenePlayer Active { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Active = null; }

        public readonly string SceneId;
        public int Line { get; private set; }
        public int LineCount { get { return lines.Count; } }
        public bool Typing { get { return typed < words.Length; } }

        readonly List<SceneLine> lines;
        readonly ScenePlace place;
        readonly SceneFigure[] figures = new SceneFigure[2]; // left, right
        readonly SceneCast[] on = new SceneCast[2];
        readonly Label nameLabel, roleLabel, textLabel;
        readonly VisualElement box, dots;
        Action done;
        string words = "";
        float typed, last, openedAt;
        int side = 1;
        bool closed;

        public CampaignScenePlayer(SceneDef scene, List<SceneLine> lines, Action done)
        {
            SceneId = scene.Id;
            this.lines = lines;
            this.done = done;
            name = "campaign-scene";
            AddToClassList("campaign-scene");
            style.position = Position.Absolute;
            style.left = style.top = style.right = style.bottom = 0;

            place = new ScenePlace(scene.Place);
            Add(place);
            for (int i = 0; i < 2; i++)
            {
                figures[i] = new SceneFigure { Flip = i == 1, name = i == 0 ? "campaign-scene-left" : "campaign-scene-right" };
                figures[i].AddToClassList("campaign-scene__figure");
                figures[i].AddToClassList(i == 0 ? "campaign-scene__figure--left" : "campaign-scene__figure--right");
                Add(figures[i]);
            }
            MenuUi.Box("campaign-scene__bar campaign-scene__bar--top", this).pickingMode = PickingMode.Ignore;
            MenuUi.Text(scene.Title, "campaign-scene__title", this, "campaign-scene-title").pickingMode = PickingMode.Ignore;

            box = MenuUi.Box("campaign-scene__box", this, "campaign-scene-box");
            box.pickingMode = PickingMode.Ignore;
            nameLabel = MenuUi.Text("", "campaign-scene__name", box, "campaign-scene-name");
            roleLabel = MenuUi.Text("", "campaign-scene__role", box, "campaign-scene-role");
            textLabel = MenuUi.Text("", "campaign-scene__words", box, "campaign-scene-words");
            var foot = MenuUi.Box("campaign-scene__foot", box);
            dots = MenuUi.Box("campaign-scene__dots", foot);
            for (int i = 0; i < lines.Count; i++) MenuUi.Box("campaign-scene__dot", dots);
            MenuUi.Text("Click or Space to go on", "campaign-scene__hint", foot);
            foreach (var e in box.Query<VisualElement>().ToList()) e.pickingMode = PickingMode.Ignore;

            Add(FrontendUi.Button("campaign-scene-skip", "Skip  (Esc)", Skip, false, "campaign-scene__skip", true));
            RegisterCallback<PointerDownEvent>(e => { if (e.button == 0) { Next(); e.StopPropagation(); } });
            RegisterCallback<DetachFromPanelEvent>(_ => { if (Active == this) Active = null; });
            Active = this;
            openedAt = last = Time.realtimeSinceStartup;
            MenuSounds.Open();
            Show(0);
            schedule.Execute(Tick).Every(33);
        }

        /// <summary>The keys while the scene is up; the menu's own key reader calls this in its place.</summary>
        public void ReadKeys()
        {
            if (Time.realtimeSinceStartup - openedAt < 0.2f) return; // the press that opened the scene
            var k = Keyboard.current;
            var pad = Gamepad.current;
            if ((k != null && k.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame)) Skip();
            else if ((k != null && (k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame))
                || (pad != null && pad.buttonSouth.wasPressedThisFrame)) Next();
        }

        /// <summary>Finishes the line being typed, or goes to the next one; after the last line the scene ends.</summary>
        public void Next()
        {
            if (closed) return;
            if (Typing) { typed = words.Length; Letters(); return; }
            if (Line + 1 < lines.Count) { MenuSounds.Hover(); Show(Line + 1); }
            else End();
        }

        public void Skip()
        {
            if (closed) return;
            MenuSounds.Back();
            End();
        }

        void End()
        {
            if (closed) return;
            var d = done;
            Close();
            d?.Invoke();
        }

        /// <summary>Takes the scene off the screen without calling back.</summary>
        public void Close()
        {
            closed = true;
            done = null;
            if (Active == this) Active = null;
            RemoveFromHierarchy();
        }

        void Show(int i)
        {
            if (lines.Count == 0) { schedule.Execute(End); return; }
            Line = i;
            var line = lines[i];
            // Whoever is already on stage keeps their side; a newcomer takes the side that did not speak last.
            int s = on[0] == line.Who ? 0 : on[1] == line.Who ? 1 : 1 - side;
            side = s;
            if (on[s] != line.Who) { on[s] = line.Who; figures[s].Enter(line.Who.Look); }
            for (int k = 0; k < 2; k++) { figures[k].Lit = k == s; figures[k].Talking = k == s; }
            nameLabel.text = line.Who.Name;
            roleLabel.text = line.Who.Role;
            words = line.Words;
            typed = 0f;
            Letters();
            for (int k = 0; k < dots.childCount; k++) dots[k].EnableInClassList("campaign-scene__dot--on", k <= i);
        }

        // The whole line is laid out from the start, the part still to come invisible, so words never jump rows.
        void Letters()
        {
            int n = Mathf.Clamp((int)typed, 0, words.Length);
            textLabel.text = n >= words.Length ? words : words.Substring(0, n) + "<alpha=#00>" + words.Substring(n);
        }

        void Tick()
        {
            if (closed || panel == null) return;
            float now = Time.realtimeSinceStartup, dt = Mathf.Min(0.1f, now - last);
            last = now;
            if (Typing)
            {
                typed = Mathf.Min(words.Length, typed + dt * LettersPerSecond);
                Letters();
            }
            place.Advance(dt);
            for (int k = 0; k < 2; k++) { if (!Typing) figures[k].Talking = false; figures[k].Advance(dt); }
        }
    }
}
