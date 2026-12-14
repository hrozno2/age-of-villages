// Match report: re-runs a save through the simulation to regenerate its event log (or reads a log), then prints a
// readable summary. Args: <project root> <file.sav | file.jsonl> [fallback log.jsonl]
//                    or: <project root> --bot-match <seed> <ticks> <out.sav>   (writes a bot-vs-bot save and its log, for trying it)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using AgeOfVillages.Sim;
using UnityEngine;

static class Program
{
    static GameDefs defs;

    static int Main(string[] args)
    {
        if (args.Length < 2) { Console.Error.WriteLine("usage: match-report.sh <file.sav | file.jsonl> [log.jsonl]"); return 2; }
        defs = JsonUtility.FromJson<GameDefs>(File.ReadAllText(Path.Combine(args[0], "Assets/Game/Data/Resources/defs.json")));

        if (args[1] == "--bot-match")
        {
            var s = new MatchSession(MapLayout.Badlands, int.Parse(args[2]), 5, 0, defs) { BotPlaysHuman = true };
            var log = new List<string>();
            new MatchLog(s, log.Add);
            int ticks = int.Parse(args[3]);
            while (s.Match.State.Tick < ticks && s.Match.State.Winner == Winner.None) s.Step();
            File.WriteAllText(args[4], SaveFile.From(s).Write());
            File.WriteAllLines(Path.ChangeExtension(args[4], ".jsonl"), log);
            Console.WriteLine("wrote " + args[4] + " at tick " + s.Match.State.Tick);
            return 0;
        }

        string file = args[1], fallback = args.Length > 2 ? args[2] : null;
        List<string> lines = null;
        if (file.EndsWith(".jsonl", StringComparison.OrdinalIgnoreCase)) lines = File.ReadAllLines(file).ToList();
        else
        {
            var save = SaveFile.Parse(File.ReadAllText(file));
            var regenerated = new List<string>();
            var session = Replay.Run(save, defs, x => new MatchLog(x, regenerated.Add), out var error);
            if (session != null)
            {
                lines = regenerated;
                Console.WriteLine("Re-ran " + Path.GetFileName(file) + " through this build: checksum matches at tick " + save.Tick + ".");
            }
            else
            {
                Console.WriteLine("The save does not match this build of the game (" + error + ")");
                if (fallback == null && save.Extra("log") != null)
                {
                    var guess = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(Path.GetFullPath(file))), "logs", save.Extra("log"));
                    if (File.Exists(guess)) fallback = guess;
                }
                if (fallback == null) { Console.WriteLine("No log file to fall back on."); return 1; }
                Console.WriteLine("Falling back on the recorded log " + fallback);
                lines = File.ReadAllLines(fallback).ToList();
            }
        }
        Report(lines.Where(l => l.Trim().Length > 0).Select(l => JsonDocument.Parse(l).RootElement).ToList());
        return 0;
    }

    static string Clock(int tick) { int s = tick / 10; return (s / 60) + ":" + (s % 60).ToString("00"); }
    static int I(JsonElement e, string k) { return e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : 0; }
    static string S(JsonElement e, string k) { return e.TryGetProperty(k, out var v) ? (v.ValueKind == JsonValueKind.String ? v.GetString() : v.ToString()) : ""; }

    static void Report(List<JsonElement> ev)
    {
        var start = ev.FirstOrDefault(e => S(e, "e") == "start");
        int human = I(start, "human");
        Console.WriteLine();
        Console.WriteLine("== Match: " + S(start, "layout") + ", seed " + I(start, "seed") + ", teams of " + I(start, "teamSize") + "; you are player " + human);
        var end = ev.FirstOrDefault(e => S(e, "e") == "end");
        int last = ev.Count > 0 ? ev.Max(e => I(e, "t")) : 0;
        if (end.ValueKind != JsonValueKind.Undefined)
        {
            string w = S(end, "winner");
            string who = w == "Draw" ? "draw" : (w == "Player" + human ? "you won" : "you lost");
            Console.WriteLine("Ended at " + Clock(I(end, "t")) + ": " + w + " (" + who + "), " + S(end, "reason"));
        }
        else Console.WriteLine("Not finished: stopped at " + Clock(last));

        Console.WriteLine();
        Console.WriteLine("== Timeline (towers, buildings lost, High noon, saves, loads, errors)");
        foreach (var e in ev)
        {
            string k = S(e, "e"), line = null;
            switch (k)
            {
                case "tower_fell": line = "p" + I(e, "p") + " lost lane " + I(e, "lane") + " tier " + I(e, "tier") + " tower"; break;
                case "destroyed": line = "p" + I(e, "p") + " lost " + S(e, "def"); break;
                case "high_noon": line = "High noon step " + I(e, "step"); break;
                case "save": case "load": line = k + " " + S(e, "slot"); break;
                case "end": line = "end: " + S(e, "winner") + ", " + S(e, "reason"); break;
                default: if (k.StartsWith("unity_")) line = k + ": " + S(e, "message"); break;
            }
            if (line != null) Console.WriteLine("  " + Clock(I(e, "t")).PadLeft(6) + "  " + line);
        }

        Console.WriteLine();
        Console.WriteLine("== What you did (human-side commands; buildings finished)");
        var skip = new HashSet<string> { "SetBoardSlot", "SetTarget", "Trade", "SetHeroFocus", "SetHeroStance", "AutoWorkers", "SetWorkers", "MoveBoardToken" };
        var counts = new SortedDictionary<string, int>();
        foreach (var e in ev)
        {
            string k = S(e, "e");
            if (k == "cmd" && I(e, "p") == human)
            {
                string cmd = S(e, "cmd"), type = cmd.Split(' ')[0];
                counts[type] = counts.TryGetValue(type, out var n) ? n + 1 : 1;
                if (!skip.Contains(type)) Console.WriteLine("  " + Clock(I(e, "t")).PadLeft(6) + "  " + Describe(cmd));
            }
            else if (k == "built" && I(e, "p") == human) Console.WriteLine("  " + Clock(I(e, "t")).PadLeft(6) + "  finished " + S(e, "def"));
        }
        Console.WriteLine("  command counts: " + string.Join(", ", counts.Select(kv => kv.Key + " " + kv.Value)));

        var snaps = ev.Where(e => S(e, "e") == "snapshot").ToList();
        Console.WriteLine();
        Console.WriteLine("== Per minute (p: food wood gold | rate/min food wood gold | people/housing workers | buildings tier research | towers per lane | structure hp | board)");
        foreach (var sn in snaps)
            foreach (var p in sn.GetProperty("players").EnumerateArray())
                Console.WriteLine("  " + Clock(I(sn, "t")).PadLeft(6) + " p" + I(p, "p") + ": " +
                    $"{I(p, "food"),5} {I(p, "wood"),5} {I(p, "gold"),5} | {I(p, "foodRate"),4} {I(p, "woodRate"),4} {I(p, "goldRate"),4} | " +
                    $"{I(p, "people"),3}/{I(p, "housing"),-3} {I(p, "workers"),3} | {I(p, "buildings"),3} T{I(p, "hallTier")} R{p.GetProperty("research").GetArrayLength()} | " +
                    $"{S(p, "towers"),-9} | {I(p, "structureHp"),6} | {p.GetProperty("board").GetArrayLength()} units");

        Console.WriteLine();
        Console.WriteLine("== Heroes (at the end; deaths, mode share over the match, damage dealt)");
        if (snaps.Count > 0)
        {
            var lastSnap = snaps[snaps.Count - 1];
            var deaths = ev.Where(e => S(e, "e") == "hero_died").GroupBy(e => I(e, "p") * 100 + I(e, "hero")).ToDictionary(g => g.Key, g => g.Count());
            foreach (var h in lastSnap.GetProperty("heroes").EnumerateArray())
            {
                int p = I(h, "p"), slot = I(h, "hero");
                var share = new Dictionary<string, double>();
                long dealt = 0;
                foreach (var sn in snaps)
                    foreach (var x in sn.GetProperty("heroes").EnumerateArray())
                    {
                        if (I(x, "p") != p || I(x, "hero") != slot) continue;
                        dealt += I(x, "dealt");
                        foreach (var m in x.GetProperty("modeShare").EnumerateObject())
                            share[m.Name] = (share.TryGetValue(m.Name, out var v) ? v : 0) + m.Value.GetInt32() / (double)snaps.Count;
                    }
                Console.WriteLine($"  p{p} {S(h, "name"),-10} lv{I(h, "level"),-2} hp {I(h, "hp"),5} gold {I(h, "gold"),5} lane {I(h, "lane")} {S(h, "mode"),-7} deaths {(deaths.TryGetValue(p * 100 + slot, out var dn) ? dn : 0),2} dealt {dealt,7}  " +
                    string.Join(" ", share.OrderByDescending(kv => kv.Value).Select(kv => kv.Key + " " + Math.Round(kv.Value) + "%")));
            }
        }

        var bought = ev.Where(e => S(e, "e") == "item_bought").ToList();
        if (ev.Any(e => S(e, "e") == "craft_queued") || bought.Count > 0)
        {
            Console.WriteLine();
            Console.WriteLine("== Items (Hero Shop: crafted, sold to heroes, gold paid to the town; each hero's buys and the times it went without)");
            for (int p = 0; p < 2; p++)
            {
                int queued = ev.Count(e => S(e, "e") == "craft_queued" && I(e, "p") == p);
                int auto = ev.Count(e => S(e, "e") == "craft_queued" && I(e, "p") == p && I(e, "auto") == 1);
                int done = ev.Count(e => S(e, "e") == "craft_finished" && I(e, "p") == p);
                var mine = bought.Where(e => I(e, "p") == p).ToList();
                Console.WriteLine("  p" + p + ": queued " + queued + " (" + auto + " by the toggle), crafted " + done + ", sold " + mine.Count + " for " + mine.Sum(e => I(e, "price")) + " gold");
                foreach (var g in mine.GroupBy(e => I(e, "hero")).OrderBy(g => g.Key))
                {
                    int without = ev.Count(e => S(e, "e") == "went_without" && I(e, "p") == p && I(e, "hero") == g.Key);
                    Console.WriteLine($"    {S(g.First(), "name"),-15} " + string.Join(", ", g.Select(e => S(e, "item") + " " + I(e, "price") + "g @" + Clock(I(e, "t")))) +
                        (without > 0 ? "; went without " + without + "x" : ""));
                }
            }
        }

        var chat = ev.Where(e => S(e, "e") == "chat").ToList();
        if (chat.Count > 0 && snaps.Count > 0)
        {
            Console.WriteLine();
            Console.WriteLine("== Morale and chat (personality, morale at the end, requests asked / met / complained about; then the side's lines)");
            foreach (var h in snaps[snaps.Count - 1].GetProperty("heroes").EnumerateArray())
                Console.WriteLine($"  p{I(h, "p")} {S(h, "name"),-15} {S(h, "personality"),-14} morale {I(h, "morale"),4}  asked {I(h, "asked"),2} met {I(h, "met"),2} complained {I(h, "ignored"),2}");
            for (int p = 0; p < 2; p++)
            {
                var mine = chat.Where(e => I(e, "p") == p).ToList();
                Console.WriteLine("  p" + p + ": " + mine.Count + " lines; " + string.Join(", ", mine.GroupBy(e => S(e, "event")).OrderByDescending(g => g.Count()).Select(g => g.Key + " " + g.Count())));
            }
            Console.WriteLine("  Your side's lines:");
            foreach (var e in chat.Where(e => I(e, "p") == human).Take(60))
                Console.WriteLine("  " + Clock(I(e, "t")).PadLeft(6) + "  " + S(e, "name") + ": " + S(e, "text") + "  (" + S(e, "event") + ", morale " + I(e, "morale") + ")");
        }

        Console.WriteLine();
        int fell0 = ev.Count(e => S(e, "e") == "tower_fell" && I(e, "p") == 0), fell1 = ev.Count(e => S(e, "e") == "tower_fell" && I(e, "p") == 1);
        Console.WriteLine("== Towers lost: p0 " + fell0 + ", p1 " + fell1 + ". Waves sent: p0 " + ev.Count(e => S(e, "e") == "wave" && I(e, "p") == 0) +
            ", p1 " + ev.Count(e => S(e, "e") == "wave" && I(e, "p") == 1) + ". Abilities fired: " + ev.Count(e => S(e, "e") == "ability") + ".");
    }

    static string Describe(string cmd)
    {
        // Def indexes as their ids, so the line reads without defs.json open.
        var parts = cmd.Split(' ');
        var shown = parts.Skip(1).Where(p => !p.StartsWith("Player=")).Select(p =>
        {
            var kv = p.Split('=');
            if (kv.Length == 2 && int.TryParse(kv[1], out var i))
            {
                if ((kv[0] == "Def" || kv[0] == "Into") && i >= 0 && i < defs.buildings.Count) return defs.buildings[i].id;
                if (kv[0] == "Research" && defs.tech?.research != null && i >= 0 && i < defs.tech.research.Count) return defs.tech.research[i].id;
                if (kv[0] == "UnitDef" && i >= 0 && i < defs.units.Count) return defs.units[i].id;
            }
            return p;
        });
        return parts[0] + " " + string.Join(" ", shown);
    }
}
