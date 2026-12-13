using System;
using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Owns the running match: creates it, ticks it at 10 Hz from an accumulator, lets the bot play player 1, and
    /// forwards the view's commands. Views read <see cref="Match"/>; nothing here writes to its state directly.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class MatchRunner : MonoBehaviour
    {
        public const float TickSeconds = 0.1f;
        const int MaxTicksPerFrame = 5;
        const int BotThinkInterval = 10;

        public int Seed = 1;
        public int HumanPlayer = 0;
        [Tooltip("The map: Badlands (three lanes, five heroes a side) by default; one lane or the old three-lane map for tests. Play again keeps it.")]
        public MapLayout Layout = MapLayout.Badlands;

        /// <summary>If set, the next runner to wake uses this layout instead of its own and clears it (tests pick a map this way).</summary>
        public static MapLayout? StartLayout;
        public bool Paused;

        [Header("Debug")]
        [Tooltip("DEBUG: multiplies the tick rate (the per-frame cap scales with it). 1 for normal play.")]
        [Range(1, 64)] public int DebugSpeed = 1;
        [Tooltip("DEBUG: a second bot also plays the human's side, to watch a whole match unattended.")]
        public bool DebugBotPlaysHuman;

        public Match Match { get; private set; }

        /// <summary>0..1: how far real time has advanced from the last tick towards the next.</summary>
        public float TickAlpha { get; private set; }

        /// <summary>Raised after a new match is created (on start and on every Restart).</summary>
        public event Action MatchStarted;

        /// <summary>Raised after every single tick, so views can sample state changes that last only one tick.</summary>
        public event Action Ticked;

        readonly List<Command> botOutput = new List<Command>();
        BotController bot, humanBot;
        GameDefs defs;
        float accumulator;

        void Awake()
        {
            defs = DefsLoader.Load();
            if (StartLayout.HasValue) { Layout = StartLayout.Value; StartLayout = null; }
            CreateMatch();
        }

        void Start()
        {
            MatchStarted?.Invoke();
        }

        public void Enqueue(Command c)
        {
            if (Match != null) Match.Enqueue(c);
        }

        /// <summary>
        /// Throws the current match away and starts a fresh one on the next seed and the same layout, so "Play again"
        /// meets a new map decoration and bot build order (the same sequence every session).
        /// </summary>
        public void Restart()
        {
            Seed++;
            CreateMatch();
            MatchStarted?.Invoke();
        }

        void CreateMatch()
        {
            var setup = new MatchSetup { Map = MapGenerator.Create(Layout, Seed), Seed = Seed, TeamSize = Layout == MapLayout.Badlands ? 5 : 1 };
            Match = new Match(setup, defs);
            bot = new BotController(1 - HumanPlayer, Seed);
            humanBot = new BotController(HumanPlayer, Seed + 7919);
            accumulator = 0f;
            TickAlpha = 0f;
            Paused = false;
        }

        void Update()
        {
            if (Match == null) return;
            if (Match.State.Winner != Winner.None)
            {
                TickAlpha = 1f;
                return;
            }
            // Paused: hold TickAlpha where it is, so moving units freeze in place instead of snapping ahead.
            if (Paused) return;

            int speed = Mathf.Max(1, DebugSpeed);
            accumulator += Time.deltaTime * speed;
            int ticks = 0, cap = MaxTicksPerFrame * speed;
            while (accumulator >= TickSeconds && ticks < cap)
            {
                accumulator -= TickSeconds;
                StepOnce();
                ticks++;
            }
            if (ticks == cap && accumulator > TickSeconds) accumulator = TickSeconds;
            TickAlpha = Mathf.Clamp01(accumulator / TickSeconds);
        }

        void StepOnce()
        {
            if (Match.State.Tick % BotThinkInterval == 0)
            {
                Think(bot);
                if (DebugBotPlaysHuman) Think(humanBot);
            }
            Match.Tick();
            Ticked?.Invoke();
        }

        void Think(BotController b)
        {
            botOutput.Clear();
            b.Think(Match, botOutput);
            for (int i = 0; i < botOutput.Count; i++) Match.Enqueue(botOutput[i]);
        }

        /// <summary>DEBUG: runs this many ticks at once (views catch up next frame). For screenshots and playtests.</summary>
        public void DebugFastForward(int tickCount)
        {
            for (int i = 0; i < tickCount && Match.State.Winner == Winner.None; i++) StepOnce();
        }
    }
}
