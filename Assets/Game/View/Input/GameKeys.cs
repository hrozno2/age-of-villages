using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AgeOfVillages.View
{
    /// <summary>One line of the keys page: a key the game reads here, or a fixed one that is only listed (Action null).</summary>
    public sealed class GameKey
    {
        public string Id, Group, Words, Shown;
        public string[] Paths;
        public InputAction Action;

        public bool Pressed { get { return Action.WasPressedThisFrame(); } }
        public bool Held { get { return Action.IsPressed(); } }
        /// <summary>What stands on the key, or the name of the mouse action.</summary>
        public string Name { get { return Action == null ? Shown : GameKeys.NameOf(Action.bindings[0].effectivePath); } }
    }

    /// <summary>
    /// Every key and mouse action of a match, in one list. The game reads its keys here, the keys page (<see cref="WikiPage"/>)
    /// shows the same lines, and a key the player changed is kept here (PlayerPrefs). The fixed ones (the mouse, Esc,
    /// Shift, the numbers, the keys that move the view) are read where they are used and hold their keys here, so that no
    /// other action can take them. HelpKeysTest finds a key that is read past this list.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class GameKeys
    {
        const string Keyboards = "<Keyboard>/", Pref = "key.";

        public static readonly List<GameKey> All = new List<GameKey>();
        public static readonly GameKey Hero, Follow, Watch, Demolish, Board, Shop, Style, Stats, Score, Bar, Wiki, Speed, Save, Load, Mute, Quieter, Louder;
        static readonly InputActionMap map = new InputActionMap("Keys");
        static InputActionRebindingExtensions.RebindingOperation listening;
        static int heard; // the frame in which the last wait ended

        /// <summary>The keys page waits for a new key, or got it in this frame: Esc, Enter and the arrows do nothing else then.</summary>
        public static bool Listening { get { return listening != null || heard == Time.frameCount; } }

        static bool quiet;

        /// <summary>The wiki is open: what is typed there is a search, so no key does anything else.</summary>
        public static bool Quiet { set { quiet = value; if (quiet) map.Disable(); else map.Enable(); } }

        /// <summary>Goes up when a key changes; the HUD binds again then, so the letters on its buttons are the new ones.</summary>
        public static int Version { get; private set; }

        // The page's order.
        static GameKeys()
        {
            string group = "Move the view";
            Fixed(group, "Arrow keys, W A S D", "Move the view.", "upArrow", "downArrow", "leftArrow", "rightArrow", "w", "a", "s", "d");
            Fixed(group, "Edge of the screen", "Hold the pointer there to move the view.");
            Fixed(group, "Mouse wheel", "Closer and farther.");
            Fixed(group, "Small map", "Click or drag on it to look there.");
            Hero = Key(group, "hero", "space", "Look at your next hero.");
            Follow = Key(group, "follow", "f", "Follow that hero. Press it again to stop.");
            Watch = Key(group, "watch", "v", "Watch the film that a card offers.");

            group = "Select";
            Fixed(group, "Click", "Select a building. On a hero's face: open the hero's card.");
            Fixed(group, "Double-click", "Select all buildings of that kind.");
            Fixed(group, "Drag", "Select every building in the box.");
            Fixed(group, "Right-click", "Let go of what you selected.");
            Fixed(group, "Point at something", "A card says what a button or a sign is for.");

            group = "Build";
            Fixed(group, "F1 to F3", "The pages of the build bar.", "f1", "f2", "f3");
            Fixed(group, "1 to 9", "Take a building from the page. Click the ground to place it.", "1", "2", "3", "4", "5", "6", "7", "8", "9");
            Fixed(group, "Shift", "Hold it to place several buildings.", "leftShift", "rightShift");
            Fixed(group, "Right-click", "Put the building back. On a planned one: cancel it. On berries, trees or gold: your builder gathers there.");
            Demolish = Key(group, "demolish", "delete", "Take the selected building down.");
            Demolish.Action.AddBinding(Keyboards + "backspace"); // the key a Mac laptop calls "delete"

            group = "Trails";
            Fixed(group, "Trail buttons", "Click one at the bottom right: all your soldiers go there.");
            Fixed(group, "Town board", "Click a trail beside a kind of soldier: only these go there.");

            group = "Windows";
            Fixed(group, "Esc", "Close what is open, or skip a film. With nothing open: pause.", "escape");
            Board = Key(group, "board", "b", "The Town board: upgrades, and who goes down which trail.");
            Shop = Key(group, "shop", "g", "The Hero Shop.");
            Style = Key(group, "style", "p", "Your play style, when there is one to choose.");
            Stats = Key(group, "stats", "i", "Statistics.");
            Score = Key(group, "score", "tab", "Hold it: the heroes of both sides.");
            Bar = Key(group, "bar", "backquote", "Hide or show the bar at the bottom.");
            Wiki = Key(group, "wiki", "h", "The wiki. With the pointer on something: its page.");

            group = "Speed, saving, sound";
            Speed = Key(group, "speed", "t", "Double speed, or normal again. Not in a LAN game.");
            Save = Key(group, "save", "f5", "Save now.");
            Load = Key(group, "load", "f9", "Load that save.");
            Mute = Key(group, "mute", "m", "Sound off, or on again.");
            Quieter = Key(group, "quieter", "minus", "Quieter.");
            Louder = Key(group, "louder", "equals", "Louder.");
        }

        static void Fixed(string group, string shown, string words, params string[] keys)
        {
            for (int i = 0; i < keys.Length; i++) keys[i] = Keyboards + keys[i];
            All.Add(new GameKey { Group = group, Shown = shown, Words = words, Paths = keys });
        }

        static GameKey Key(string group, string id, string key, string words)
        {
            var k = new GameKey { Id = id, Group = group, Words = words, Action = map.AddAction(id, InputActionType.Button, Keyboards + key) };
            All.Add(k);
            return k;
        }

        // The Input System turns every action off when play mode ends. A test run starts with the keys as they come,
        // whatever this machine's player chose.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Begin()
        {
            StopListening();
            quiet = false;
            if (!Application.isBatchMode) ReadStored();
            map.Enable();
        }

        /// <summary>Puts the player's own keys in place.</summary>
        public static void ReadStored()
        {
            foreach (var k in All)
            {
                string path = k.Action != null ? PlayerPrefs.GetString(Pref + k.Id, "") : "";
                if (path.Length > 0) k.Action.ApplyBindingOverride(0, path);
            }
            Version++;
        }

        /// <summary>
        /// Waits for a key and gives it to this action, now and in every match from here on. Esc keeps the old key, and a
        /// key that does something else is refused; <paramref name="done"/> gets the reason ("" without one).
        /// </summary>
        public static void Change(GameKey key, Action<string> done)
        {
            StopListening();
            string refused = "";
            map.Disable(); // the action must be off to change, and the pressed key must do nothing else
            listening = key.Action.PerformInteractiveRebinding(0)
                .WithControlsHavingToMatchPath("<Keyboard>")
                .WithCancelingThrough(Keyboards + "escape")
                .OnApplyBinding((_, path) =>
                {
                    var other = UserOf(path);
                    if (other == null) { key.Action.ApplyBindingOverride(0, path); PlayerPrefs.SetString(Pref + key.Id, path); Version++; }
                    else if (other != key) refused = "The key " + NameOf(path) + " is taken: " + other.Words;
                })
                .OnComplete(_ => { StopListening(); done(refused); })
                .OnCancel(_ => { StopListening(); done(""); });
            listening.Start();
        }

        /// <summary>Stops waiting for a key and turns the keys on again (done, or the page was closed).</summary>
        public static void StopListening()
        {
            if (listening == null) return;
            listening.Dispose();
            listening = null;
            heard = Time.frameCount;
            if (!quiet) map.Enable();
        }

        /// <summary>Every key as the game comes with it.</summary>
        public static void Reset()
        {
            foreach (var k in All)
            {
                if (k.Action == null) continue;
                k.Action.RemoveAllBindingOverrides();
                PlayerPrefs.DeleteKey(Pref + k.Id);
            }
            Version++;
        }

        // The line that uses a key already, or null.
        static GameKey UserOf(string path)
        {
            foreach (var k in All)
            {
                if (k.Action == null) { if (Array.IndexOf(k.Paths, path) >= 0) return k; continue; }
                foreach (var b in k.Action.bindings) if (b.effectivePath == path) return k;
            }
            return null;
        }

        /// <summary>The sign on the key of this player's keyboard, else its plain name ("Space", "F5").</summary>
        public static string NameOf(string path)
        {
            string sign = Keyboard.current != null ? InputControlPath.TryFindControl(Keyboard.current, path)?.displayName : null;
            if (sign != null && sign.Length == 1 && (char.IsLetterOrDigit(sign[0]) || char.IsPunctuation(sign[0]) || char.IsSymbol(sign[0]))) return sign.ToUpperInvariant();
            return InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice);
        }

        /// <summary>A text with its keys filled in: "{key:shop}" is the Hero Shop's key.</summary>
        public static string Fill(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf("{key:", StringComparison.Ordinal) < 0) return text;
            foreach (var k in All) if (k.Action != null) text = text.Replace("{key:" + k.Id + "}", k.Name);
            return text;
        }
    }
}
