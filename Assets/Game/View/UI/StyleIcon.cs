using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The pictures of the core game's choices, drawn in code like <see cref="DrawnIcon"/>: one for every play style, its later
    /// choices, every perk and every University upgrade, picked by the choice's id in defs.json. Cream is who or what,
    /// gold is what happens to it. An id without a picture shows its play style's.
    /// </summary>
    public sealed class StyleIcon : VisualElement
    {
        static readonly Color Gold = new Color(0.95f, 0.72f, 0.27f), Dull = new Color(0.58f, 0.5f, 0.41f), Shade = new Color(0.12f, 0.07f, 0.04f);

        // Parts, each in a box 100 wide. M, L, C and Z as in SVG; O is a circle (centre and radius). A shape inside another is a hole in it.
        const string
            // soldiers and beasts
            Man = "M36 20L39 4C46 9 54 9 61 4L64 20 88 24 88 32 68 32C70 50 60 58 50 58C40 58 30 50 32 32L12 32 12 24ZM12 110L14 80C16 66 30 62 50 62C70 62 84 66 86 80L88 110Z",
            Hat = "M2 36C10 52 30 58 50 58C70 58 90 52 98 36C88 44 78 46 71 44L64 12C61 2 54 8 50 9C46 8 39 2 36 12L29 44C22 46 12 44 2 36Z",
            Horse = "M84 0L88 8C93 12 97 18 99 24C99 28 95 30 92 29L85 27C82 32 79 36 78 41L91 44 100 56 95 60 86 52 74 52 80 60 74 70 68 68 71 60 64 53C54 56 44 55 36 52C30 54 26 58 20 60L8 72 2 70 10 56C14 50 17 46 17 40C17 34 20 30 24 27C16 26 8 28 2 36C2 24 14 18 28 21C38 23 48 24 57 22C64 16 72 8 80 5Z",
            Jockey = "M40 46C38 30 42 18 50 10L42 8 42 4 48 3 50 -6 62 -6 65 3 72 5 72 9 66 9C66 14 64 18 62 19L76 28 74 33 60 28 56 46Z",
            HorseHead = "M34 100C28 76 32 56 44 40L46 24 40 12 54 16 60 4 66 18C78 26 86 40 97 60C100 68 94 76 86 75L74 70C68 70 66 76 66 82L70 100ZO68 40 4",
            Mule = "M70 6L77 24 62 40 18 40C8 42 2 50 2 64L4 84 9 84 10 66 16 62 16 96 27 96 31 70 62 70 64 96 75 96 78 62 84 46 95 48 100 39 91 26 94 2 88 2 84 18 78 4Z",
            Bear = "O50 54 40O34 44 5O66 44 5M50 56C64 56 70 64 67 74C63 84 37 84 33 74C30 64 36 56 50 56Z",
            Grizzly = "M2 50C4 34 18 28 34 26C44 12 62 12 70 22L77 16 83 24C90 28 96 38 100 46C98 53 92 55 86 54L79 60 80 86 64 86 62 66 42 68 42 86 26 86 24 68 18 72 18 86 3 86C4 74 1 62 2 50ZO84 36 3",
            Coyote = "M98 0L74 8 62 2 62 14C50 24 40 40 34 60C24 64 18 74 18 84L2 78C2 90 10 98 24 98L78 98 78 90 68 86C66 72 70 58 78 44C84 40 84 32 82 26L100 8Z",
            Hawk = "M50 10C55 10 58 14 57 20L56 26C68 18 86 14 100 22C95 26 93 30 88 32L94 37C88 39 84 41 79 42L83 49C75 50 66 49 59 46L66 68 50 62 34 68 41 46C34 49 25 50 17 49L21 42C16 41 12 39 6 37L12 32C7 30 5 26 0 22C14 14 32 18 44 26L43 20C42 14 45 10 50 10Z",
            HawkHead = "M6 100C0 60 10 14 52 8C76 6 92 22 100 50C92 44 84 44 78 48C82 54 82 60 78 64C68 58 62 62 60 72C60 84 66 92 70 100ZO56 34 13",
            Skull = "M50 4C80 4 96 22 96 46C96 60 90 68 82 74L82 92 18 92 18 74C10 68 4 60 4 46C4 22 20 4 50 4ZO31 47 14O69 47 14M50 60L57 73 43 73Z",
            // guns, wagons and airships
            Barrel = "M12 40L84 14 92 34 22 64C12 68 4 48 12 40ZM86 10L94 7 104 34 96 37Z",
            Wheel = "O50 50 46M50 4L50 96M4 50L96 50",
            Rifle = "M96 4L99 9 50 52 45 47ZM42 44L54 56 34 76 22 98 4 82 24 66Z",
            Revolver = "M2 20L66 20 72 10 80 12 80 22C90 28 94 38 92 46L100 88 76 92 68 58 56 58 56 42 2 42ZM60 30L74 30 74 46 60 46Z",
            IronWagon = "M4 50L12 12 76 12 96 34 96 50ZM54 21L72 21 81 32 54 32ZO20 22 3O34 22 3O20 38 3O34 38 3O26 65 14O26 65 5O74 65 14O74 65 5",
            Airship = "M0 29C3 25 7 22 12 20L6 4 20 4 32 11C42 6 52 4 63 4C86 4 100 16 100 29C100 42 86 54 63 54C52 54 42 52 32 47L20 54 6 54 12 38C7 36 3 33 0 29ZM46 60L78 60 73 76 52 76ZM56 64L62 64 62 70 57 70ZM67 64L73 64 72 70 67 70Z",
            Ribs = "M10 29L97 29M34 13C54 9 84 11 97 27M34 45C54 49 84 47 97 31",
            Loco = "M4 14L50 14 50 40 92 40 92 70 8 70 8 24 4 24ZM16 26L42 26 42 44 16 44ZM68 12L90 12 86 36 72 36ZM96 66L108 86 90 86 90 74ZO20 82 9O44 82 9O68 82 9",
            Keg = "M20 6C40 0 60 0 80 6C92 34 92 66 80 94C60 100 40 100 20 94C8 66 8 34 20 6Z",
            // the town
            House = "M50 4L98 46 86 46 86 94 14 94 14 46 2 46Z",
            Tower = "M28 96L32 44 22 44 22 14 34 14 34 24 44 24 44 14 56 14 56 24 66 24 66 14 78 14 78 44 68 44 72 96ZM44 62C44 52 56 52 56 62L56 76 44 76Z",
            Bricks = "M2 28L46 28 46 48 2 48ZM51 28L98 28 98 48 51 48ZM2 53L24 53 24 73 2 73ZM29 53L71 53 71 73 29 73ZM76 53L98 53 98 73 76 73ZM2 78L46 78 46 98 2 98ZM51 78L98 78 98 98 51 98Z",
            Tomb = "M16 96L16 40C16 14 34 4 50 4C66 4 84 14 84 40L84 96ZM45 24L55 24 55 36 66 36 66 46 55 46 55 70 45 70 45 46 34 46 34 36 45 36Z",
            Pot = "M14 24L86 24C102 50 94 78 74 86L78 98 68 98 64 89 36 89 32 98 22 98 26 86C6 78 -2 50 14 24Z",
            Stall = "M8 6L92 6 100 34 0 34ZM8 40L16 40 16 98 8 98ZM84 40L92 40 92 98 84 98ZM20 68L80 68 80 98 20 98Z",
            // signs and small things
            Shield = "M50 4L92 16C94 52 84 80 50 98C16 80 6 52 8 16Z",
            Heart = "M50 94C22 70 6 54 6 34C6 16 18 6 32 6C41 6 47 11 50 19C53 11 59 6 68 6C82 6 94 16 94 34C94 54 78 70 50 94Z",
            Cross = "M36 4L64 4 64 36 96 36 96 64 64 64 64 96 36 96 36 64 4 64 4 36 36 36Z",
            Bolt = "M60 0L16 56 44 56 34 100 84 40 54 40Z",
            Spark = "M50 0C54 34 66 46 100 50C66 54 54 66 50 100C46 66 34 54 0 50C34 46 46 34 50 0Z",
            Burst = "M50 0L58 25 74 18 71 35 98 35 76 50 88 62 71 65 79 90 58 75 50 90 42 75 21 90 29 65 12 62 24 50 2 35 29 35 26 18 42 25Z",
            Flake = "M50 2L50 98M92 26L8 74M92 74L8 26M36 6L50 22 64 6M81 16L74 36 95 40M95 60L74 64 81 84M64 94L50 78 36 94M19 84L26 64 5 60M5 40L26 36 19 16",
            Cloud = "M22 60C6 60 0 48 4 38C8 28 18 26 24 28C26 12 42 4 56 8C66 10 72 18 74 26C88 22 100 32 98 46C96 56 88 60 80 60Z",
            Leaf = "M6 96C0 40 36 4 96 4C98 62 62 100 18 88Z",
            Bottle = "M38 2L62 2 62 10 59 12 59 32C76 38 84 50 84 66L84 98 16 98 16 66C16 50 24 38 41 32L41 12 38 10Z",
            Lantern = "M34 20L66 20 74 32 26 32ZM30 37L70 37 66 80 34 80ZM26 85L74 85 74 96 26 96Z",
            Bell = "M50 14C56 14 59 18 59 22C74 26 78 42 80 58L88 74 12 74 20 58C22 42 26 26 41 22C41 18 44 14 50 14ZO50 86 9",
            Horn = "M4 22C4 62 22 92 50 88C74 84 84 62 100 44L70 12C64 34 56 54 42 56C28 58 18 42 14 18Z",
            Flame = "M50 0C56 24 82 36 82 64C82 86 68 100 50 100C32 100 18 86 18 64C18 48 30 44 34 28C42 34 48 22 50 0Z",
            Aim = "O50 50 34M50 4L50 30M50 70L50 96M4 50L30 50M70 50L96 50",
            Twice = "M10 10L46 50 10 90M54 10L90 50 54 90",
            Plus = "M50 10L50 90M10 50L90 50";

        static readonly Dictionary<string, Action<Pen>> Pictures = new Dictionary<string, Action<Pen>>
        {
            // ---------- Humans ----------
            ["ironhorse"] = g => g.Fill(Barrel, 14, 8, 80).Line("M30 58L4 92 18 92").Line(Wheel, 22, 46, 46, 7),
            ["gatlingline"] = g => g.Gun(0, 0, 100).Often(),
            ["railraiders"] = g => g.Fill(Loco, 0, 10, 92).Dim().Fill("O64 12 7O48 6 6O32 4 5"),
            ["siegeworks"] = g => g.Fill(Barrel, 22, 0, 62).Line("M36 38L18 62 26 62", 0, 0, 100, 6).Line(Wheel, 28, 28, 34, 6).Squad(),
            ["armoredcolumn"] = g => g.Fill(IronWagon, 16, 6, 72).Squad(),
            ["openrange"] = g => g.Fill(Horse, 8, 28, 92).Fill(Jockey, 8, 28, 92).Gold().Line("M0 34L22 34M0 90L20 90M0 48L12 48", 0, 0, 100, 6),
            ["stampede"] = g => g.Dim().Fill(Horse, 34, 2, 64).Shade().Line(Horse, 4, 18, 64, 7).Dim().Fill(Horse, 4, 18, 64).Shade().Line(Horse, 24, 42, 74, 7).Cream().Fill(Horse, 24, 42, 74).Gold().Fill("O8 88 7O20 94 5O5 74 4"),
            ["posse"] = g => g.Fill(Man, 8, -2, 72).Fill("M12 78L76 78 78 100 10 100Z").Shade().Line("M4 70C4 90 84 90 84 70", 0, 0, 100, 15).Gold().Line("M18 58C8 60 4 65 4 70C4 90 84 90 84 70C84 65 80 60 70 58M84 70C100 60 80 34 97 6", 0, 0, 100, 7).Fill("O84 70 6"),
            ["hawkeyes"] = g => g.Fill(HawkHead, 2, 0, 96).Gold().Fill("O56 33 7"),
            ["supplytrain"] = g => g.Fill(Mule, 0, 8, 92).Gold().Fill("M20 14L54 14 54 38 20 38ZM35 14L39 14 39 38 35 38Z"),
            ["medicineshow"] = g => g.Fill(Bottle + "M43 52L57 52 57 62 67 62 67 76 57 76 57 86 43 86 43 76 33 76 33 62 43 62Z", 4, 6, 74).Gold().Fill(Spark, 62, 0, 38).Fill(Spark, 76, 46, 24),
            ["revivaltent"] = g => g.Fill("M50 10L98 96 70 96 50 48 30 96 2 96Z").Gold().Line("M50 96L50 66M38 76L50 62 62 76").Line("M50 10L50 -2M43 4L57 4", 0, 0, 100, 6),
            ["stormcallers"] = g => g.Fill(Cloud, 0, 0, 96).Gold().Fill(Bolt, 14, 46, 52).Often(),
            ["sermon"] = g => g.Fill("M48 40C36 30 18 30 4 34L4 92C18 88 36 88 48 96ZM52 40C64 30 82 30 96 34L96 92C82 88 64 88 52 96ZM70 46L78 46 78 54 86 54 86 62 78 62 78 78 70 78 70 62 62 62 62 54 70 54Z").Gold().Line("M50 4L50 20M24 8L30 20M76 8L70 20", 0, 0, 100, 7),
            ["skydock"] = g => g.Fill(Airship, 0, 4, 84).Shade().Line(Ribs, 0, 4, 84, 3).Gold().Line("M93 96L93 30M80 96L100 96M93 30L86 28", 0, 0, 100, 7),
            // ---------- Orcs ----------
            ["brawlpit"] = g => g.Fist(0, 0, 100).Gold().Line("M50 4L50 16M20 8L26 20M80 8L74 20", 0, 0, 100, 7),
            ["ringthebell"] = g => g.Fill(Bell, 2, 2, 58).Gold().Line("M8 6C2 14 0 22 1 30M58 6C64 14 66 22 65 30", 0, 0, 100, 6).Cream().Fist(46, 42, 58),
            ["pickafight"] = g => g.Line("M8 62L20 62", 0, 0, 100, 22).Fill("M24 46C24 40 28 38 32 38L48 38C54 38 56 42 56 46L56 78C56 84 52 86 48 86L32 86C28 86 24 84 24 78Z").Shade().Line("M42 50L56 50M42 62L56 62M42 74L56 74", 0, 0, 100, 4).Cream().Fill("O88 64 12").Fill(Hat, 54, 0, 46).Gold().Fill(Burst, 50, 38, 40),
            ["frontrow"] = g => g.Fist(20, 2, 60).Squad(),
            ["secondround"] = g => g.Fill(Man, 46, 2, 54).Dim().Fill("O13 84 10M28 74L80 74C88 74 92 80 92 86L92 94 28 94Z").Gold().Line("M12 64C10 42 20 28 32 24", 0, 0, 100, 8).Fill("M26 10L48 20 32 38Z"),
            ["scrapyard"] = g => g.Fill("O38 40 27M30 8L46 8 46 16 30 16Z").Line("M38 8C38 -4 58 -4 68 8", 0, 0, 100, 5).Shade().Line("M4 66L94 66", 0, 0, 100, 10).Cream().Fill("M2 66L96 66 88 82 10 82Z").Line("O28 88 9O70 88 9", 0, 0, 100, 7).Gold().Fill(Burst, 62, 0, 38),
            ["biggerbangs"] = g => g.Gold().Fill(Burst, 0, 4, 100).Cream().Fill(Burst, 24, 28, 52),
            ["rustrush"] = g => g.Dim().Fill(IronWagon, 34, 2, 62).Cream().Fill(IronWagon, 24, 40, 74).Gold().Line("M0 52L18 52M0 66L14 66M0 80L18 80", 0, 0, 100, 7),
            ["junkparade"] = g => g.Fill("M10 58L6 34 28 30 30 22 54 26 56 16 90 20 94 58Z").Shade().Line("M30 32L32 58M56 26L58 58M34 44L56 40", 0, 0, 100, 4).Cream().Line("O28 70 10O74 70 10", 0, 0, 100, 7).Gold().Line("M20 32L20 4", 0, 0, 100, 5).Fill("M20 4L44 10 20 18Z"),
            ["bigbarrels"] = g => g.Fill("M0 82L78 82 84 98 -4 98ZM20 53L58 15 82 39 48 79C38 92 8 66 20 53ZM61 6L66 2 98 32 93 37Z").Shade().Line("M34 38L62 66", 0, 0, 100, 5).Line("M4 82L74 82", 0, 0, 100, 4).Gold().Line("M20 46C14 42 14 36 12 30", 0, 0, 100, 5).Fill(Burst, -4, 0, 34),
            ["wildhunt"] = g => g.Line("M22 98L10 74C2 40 14 6 50 6C86 6 98 40 90 74L78 98", 0, 0, 100, 11).Shade().Fill("O9 50 3O20 22 3O80 22 3O91 50 3").Cream().Fill("O32 40 8O68 40 8").Fill(Bear, 24, 34, 52).Gold().Fill("M46 67L54 67 50 72Z"),
            ["huntinghorn"] = g => g.Fill(Horn, 0, 6, 58).Gold().Line("M52 8C60 10 66 16 68 24M54 -2C68 0 78 10 80 22", 0, 0, 100, 6).Cream().Fill(Horse, 20, 44, 82),
            ["bloodtrail"] = g => g.Fill(Hat, 42, 2, 56).Gold().Fill("M12 74C14 80 20 84 20 90C20 96 16 98 12 98C8 98 4 96 4 90C4 84 10 80 12 74ZM34 58C36 64 41 68 41 74C41 80 38 82 34 82C30 82 27 80 27 74C27 68 32 64 34 58ZM54 42C56 48 60 51 60 56C60 61 57 63 54 63C51 63 48 61 48 56C48 51 52 48 54 42Z"),
            ["bearline"] = g => g.Fill(Grizzly, 8, 0, 84).Squad(),
            ["coyotepack"] = g => g.Gold().Fill("O74 26 22").Dim().Fill(Coyote, 0, 40, 50).Cream().Fill(Coyote, 30, 28, 70),
            // ---------- Elves ----------
            ["heartwood"] = g => g.Fill("M50 0C60 -3 72 2 76 11C90 11 100 23 95 37C100 50 90 62 77 61C70 70 58 71 50 67C42 71 30 70 23 61C10 62 0 50 5 37C0 23 10 11 24 11C28 2 40 -3 50 0ZM43 70L57 70 61 98 39 98Z").Line("M22 97L78 97", 0, 0, 100, 6).Shade().Line(Heart, 28, 13, 44, 9).Gold().Fill(Heart, 28, 13, 44),
            ["secondspring"] = g => g.Fill(Tomb, 14, 32, 72).Gold().Line("M50 34L50 18", 0, 0, 100, 6).Fill("M50 24C36 24 28 16 26 2C40 2 50 10 50 24ZM50 20C50 8 60 0 74 0C74 14 64 20 50 20Z"),
            ["deeproots"] = g => g.Tree(18, -4, 64).Line("M50 62L50 96M50 66C40 72 30 74 22 90M50 66C60 72 70 74 78 90M44 74C40 84 38 88 38 96M56 74C60 84 62 88 62 96", 0, 0, 100, 6).Gold().Line("M12 58L12 44M88 58L88 44", 0, 0, 100, 5).Fill(Heart, 1, 24, 22).Fill(Heart, 77, 24, 22),
            ["leafhealers"] = g => g.Fill(Leaf, 0, 0, 92).Shade().Line("M14 84L74 24", 0, 0, 100, 5).Shade().Line(Cross, 52, 52, 46, 12).Gold().Fill(Cross, 52, 52, 46),
            ["livingwalls"] = g => g.Fill(Bricks).Shade().Line("M50 98C30 80 74 66 48 46C40 38 52 28 50 18", 0, 0, 100, 14).Gold().Line("M50 98C30 80 74 66 48 46C40 38 52 28 50 18", 0, 0, 100, 6).Fill(Leaf, 52, -4, 34).Fill("M44 48C30 46 22 38 18 24C34 24 44 32 44 48ZM62 74C76 74 86 66 90 52C74 52 64 60 62 74Z"),
            ["longshot"] = g => g.Fill(Rifle).Line("M74 10L52 30", 0, 0, 100, 8).Gold().Line(Aim, 44, 44, 58, 6),
            ["quickhands"] = g => g.Fill(Rifle, 0, 0, 92).Line("M70 10L50 28", 0, 0, 100, 7).Often(),
            ["namedbullets"] = g => g.Fill("M26 98L26 88 74 88 74 98ZM30 84L30 48 70 48 70 84ZM30 44C30 26 40 8 50 2C60 8 70 26 70 44Z").Shade().Fill(Hat, 34, 54, 32).Gold().Line("M8 50L18 50M82 50L92 50M14 20L22 28M86 20L78 28", 0, 0, 100, 6),
            ["firingline"] = g => g.Fill("M100 14L100 20 40 24 30 22 6 34 2 20 28 12 40 12ZM100 46L100 52 40 56 30 54 6 66 2 52 28 44 40 44ZM100 78L100 84 40 88 30 86 6 98 2 84 28 76 40 76Z", 0, 0, 80).Gold().Fill(Burst, 80, 2, 22).Fill(Burst, 80, 28, 22).Fill(Burst, 80, 54, 22),
            ["treetopwatch"] = g => g.Fill("M50 30L74 58 64 58 84 80 58 80 58 98 42 98 42 80 16 80 36 58 26 58Z").Line("M22 34L78 34", 0, 0, 100, 7).Gold().Eye(18, -4, 64),
            ["windriders"] = g => g.Dim().Fill(HorseHead, -8, 16, 62).Fill(HorseHead, 10, 8, 68).Shade().Line(HorseHead, 28, 0, 74, 9).Cream().Fill(HorseHead, 28, 0, 74).Gold().Line("M0 88L20 88M0 74L12 74", 0, 0, 100, 6),
            ["dawnraid"] = g => g.Gold().Fill("M20 62C20 22 80 22 80 62Z").Line("M50 14L50 6M20 26L14 20M80 26L86 20M8 50L2 48M92 50L98 48", 0, 0, 100, 6).Shade().Line(Horse, 12, 38, 78, 8).Cream().Fill(Horse, 12, 38, 78),
            ["silverspurs"] = g => g.Fill(HorseHead, -10, 26, 70).Gold().Line(Aim, 40, -2, 62, 6).Cream().Fill(Hat, 56, 18, 30),
            ["leafsails"] = g => g.Fill("M0 34C20 4 60 -6 100 6C92 46 56 66 14 52ZM36 70L66 66 62 82 42 84Z").Shade().Line("M8 44C36 36 60 26 84 14M40 34L36 20M58 27L56 12M44 34L54 46M60 26L72 36", 0, 0, 100, 4).Gold().Line("M40 58L42 70M62 52L60 66", 0, 0, 100, 5),
            ["outriders"] = g => g.Fill(Horse, 0, 32, 86).Fill(Jockey, 0, 32, 86).Gold().Line(Plus, 72, 0, 28),
            // ---------- Glacians ----------
            ["deeproad"] = g => g.Fill("M0 34L10 34 10 60C10 100 90 100 90 60L90 34 100 34 100 100 0 100ZM36 34L64 34 64 58C64 68 36 68 36 58Z").Gold().Line("M23 40L23 60C23 84 77 84 77 60L77 22", 0, 0, 100, 9).Fill("M60 26L77 0 94 26Z"),
            ["breaktheice"] = g => g.Fill(Man, 20, 22, 60).Shade().Line("M8 86L20 80 34 92 50 80 66 92 80 80 92 86", 0, 0, 100, 16).Cream().Line("M4 92L20 83 34 95 50 83 66 95 80 83 96 92", 0, 0, 100, 7).Gold().Fill(Spark, 10, 8, 24).Fill(Spark, 38, -2, 24).Fill(Spark, 66, 8, 24),
            ["shortcut"] = g => g.Line("M26 95C-10 72 50 62 32 44C18 30 -8 26 16 5", 0, 0, 100, 9).Gold().Line("M70 95L70 26", 0, 0, 100, 13).Fill("M44 34L70 0 96 34Z"),
            ["icedrills"] = g => g.Fill(IronWagon, 0, 18, 68).Gold().Fill("M68 20L104 44 68 66Z").Shade().Line("M76 24L72 64M86 30L82 58", 0, 0, 100, 4),
            ["powdersleds"] = g => g.Fill(Keg, 8, 12, 34).Fill(Keg, 46, 12, 34).Shade().Line("M12 26L38 26M12 40L38 40M50 26L76 26M50 40L76 40", 0, 0, 100, 4).Cream().Fill("M4 52L86 52 86 60 4 60Z").Line("M20 60L20 80M68 60L68 80M4 82L80 82C96 82 100 66 90 60", 0, 0, 100, 7).Gold().Line("M24 12C24 2 34 2 38 -4", 0, 0, 100, 5),
            ["frozenwall"] = g => g.Fill(House + "M43 46L57 46 57 57 68 57 68 71 57 71 57 82 43 82 43 71 32 71 32 57 43 57Z", 18, 18, 64).Gold().Line("M8 66C-2 34 16 8 46 8M92 34C102 66 84 92 54 92", 0, 0, 100, 7).Fill("M42 -2L60 8 42 18ZM58 82L40 92 58 102Z"),
            ["iceshot"] = g => g.Fill(Tower, -16, 2, 96).Gold().Line(Flake, 62, 14, 38, 5).Line("M58 10L67 10M58 54L67 54", 0, 0, 100, 6),
            ["hail"] = g => g.Gun(-6, 28, 74).Gold().Fill("O80 38 7O92 24 6O76 20 6O90 6 5O66 4 5").Often(),
            ["movingwall"] = g => g.Fill(Bricks, 10, -14, 84).Line("O28 84 10O76 84 10", 0, 0, 100, 8).Gold().Line("M0 30L4 30M0 48L4 48M0 64L4 64"),
            ["coldwelcome"] = g => g.Fill(Barrel, 0, 30, 66).Line("M12 66L-2 92 8 92", 0, 0, 100, 7).Line(Wheel, 8, 60, 36, 6).Gold().Line(Flake, 58, 0, 42, 5),
            ["longwinter"] = g => g.Fill("O40 46 34").Fill("M2 86C2 76 8 74 16 74L66 74C76 74 76 66 76 56L76 40C76 34 92 32 96 42C100 56 98 72 92 80C88 86 82 88 74 88L2 88Z").Line("M84 38L78 20M90 38L96 20", 0, 0, 100, 5).Shade().Line(Flake, 16, 22, 48, 5),
            ["deepfreeze"] = g => g.Fill(Man, 28, 28, 44).Line("M8 24L70 24 70 96 8 96ZM8 24L28 6 90 6 70 24M90 6L90 78 70 96", 4, 0, 96, 6).Gold().Line("M20 40L20 58M20 68L20 70", 0, 0, 100, 5),
            ["frostlanterns"] = g => g.Fill(Man, -4, 0, 74).Shade().Line(Bolt, 40, 0, 44, 8).Gold().Fill(Bolt, 40, 0, 44).Often(),
            ["longsleep"] = g => g.Line("M4 40L4 92M4 78L96 78M96 78L96 92", 0, 0, 100, 8).Fill("O22 58 10M36 52C54 46 78 50 92 58L92 72 36 72Z").Gold().Fill("M50 34C50 12 90 12 90 34Z").Line("M70 6L70 0M46 16L42 11M94 16L98 11", 0, 0, 100, 5),
            ["winterrations"] = g => g.Fill("M2 48L98 48C96 74 82 88 68 92L68 98 32 98 32 92C18 88 4 74 2 48Z").Shade().Fill(Cross, 38, 56, 24).Gold().Line("M28 38C20 28 36 22 28 10M50 38C42 28 58 22 50 10M72 38C64 28 80 22 72 10", 0, 0, 100, 6),
            // ---------- Ancient Elves ----------
            ["stormspire"] = g => g.Fill(Man, 4, 8, 82).Shade().Line(Bolt, 44, 34, 56, 9).Gold().Fill(Bolt, 44, 34, 56),
            ["thunderhead"] = g => g.Fill(Cloud, 0, 0, 100).Gold().Fill(Bolt, 8, 48, 32).Fill(Bolt, 54, 48, 32).Dim().Fill(Man, 34, 66, 30),
            ["longspark"] = g => g.Fill(Man, 0, 14, 74).Gold().Fill(Spark, 64, 0, 36).Fill(Spark, 64, 44, 36),
            ["stormkites"] = g => g.Fill(Airship).Shade().Line(Ribs, 0, 0, 100, 3).Gold().Fill(Bolt, 8, 54, 46),
            ["lampbearers"] = g => g.Fill(Man, 10, 0, 58).Shade().Line(Bolt, 48, 6, 46, 8).Gold().Fill(Bolt, 48, 6, 46).Squad(),
            ["brightgrid"] = g => g.Fill(Man, 27, 20, 46).Gold().Line(Shield, 5, 0, 90, 9),
            ["livingcopper"] = g => g.Fill(House).Shade().Line("M50 20L40 38 58 52 44 68 54 92", 0, 0, 100, 6).Gold().Line("M38 30L54 34M42 48L58 42M44 62L60 58M42 78L58 76", 0, 0, 100, 6),
            ["mirrorguard"] = g => g.Fill(Shield, 0, 0, 84).Shade().Line("M24 44L46 18M28 62L62 22", 0, 0, 100, 6).Often(),
            ["glasscarriage"] = g => g.Fill("M10 14L90 14 96 66 4 66ZM18 24L46 24 46 48 16 48ZM54 24L82 24 84 48 54 48Z").Line("O24 80 12O76 80 12", 0, 0, 100, 7).Gold().Line("M24 42L36 30M60 42L72 30", 0, 0, 100, 5).Line("M4 8L96 8", 0, 0, 100, 6),
            ["lightkeepers"] = g => g.Dim().Fill(Man, 0, 40, 46).Cream().Fill(Man, 54, 40, 46).Gold().Line("M22 32C28 10 66 8 74 24", 0, 0, 100, 8).Fill("M62 24L88 18 80 42Z").Fill(Spark, 34, 26, 30),
            ["walkinglight"] = g => g.Fill("O62 12 9").Line("M54 26L44 46M56 28L78 32M50 32L30 24M44 46L66 52 74 68M44 46L26 56 8 50", 0, 0, 100, 10).Gold().Line("M6 94C16 72 66 66 86 86", 0, 0, 100, 7).Fill("M94 72L98 100 72 94Z").Fill(Spark, 74, 2, 24),
            ["lamplitroad"] = g => g.Fill("M40 30L60 30 92 98 8 98ZM48 40L52 40 53 52 47 52ZM46 62L54 62 56 82 44 82Z").Line("M10 60L10 34M90 60L90 34", 0, 0, 100, 5).Gold().Fill("O10 26 9O90 26 9").Line("M36 18L50 4 64 18", 0, 0, 100, 7),
            ["lightriders"] = g => g.Fill(Horse, 6, 30, 94).Gold().Fill(Spark, 0, 58, 30).Fill(Spark, 28, 0, 30).Fill(Spark, 6, 18, 18),
            ["hunterslamp"] = g => g.Lamp(-14, 8, 66).Gold().Fill("M42 40L100 10 100 92 42 64Z").Shade().Fill(Hat, 56, 34, 42),
            ["farlanterns"] = g => g.Fill(Hawk).Gold().Lamp(31, 64, 38),
            // ---------- Hags ----------
            ["blackkettle"] = g => g.Kettle(10, 34, 66).Fill(Skull, 8, 0, 34).Gold().Fill(Cross, 56, 2, 32),
            ["stickybrew"] = g => g.Fill("M34 0L68 0 66 44 92 58C98 62 98 70 96 76L32 76Z").Gold().Fill("M0 98C2 84 18 80 32 82L32 74 42 74 42 82 58 82 58 74 68 74 68 82 84 82 84 74 92 74 92 84C98 86 100 92 100 98Z"),
            ["thickbroth"] = g => g.Line("M84 2L52 56", 0, 0, 100, 9).Fill("M2 56L70 56C70 80 56 94 36 94C16 94 2 80 2 56Z").Gold().Fill(Cross, 22, 14, 32).Often(),
            ["roundforall"] = g => g.Fill(Bottle, 0, 14, 34).Fill(Bottle, 33, 2, 34).Fill(Bottle, 66, 14, 34).Line("M4 58L96 58", 0, 0, 100, 7).Squad(),
            ["secondpot"] = g => g.Kettle(8, 10, 54).Gold().Fill(Bolt, 60, 6, 46).Squad(),
            ["crookedcourt"] = g => g.Hand(0, 0, 100),
            ["quicksentence"] = g => g.Hand(-4, 30, 50).Hand(54, 30, 50).Hand(22, 0, 58),
            ["summons"] = g => g.Dim().Fill(Man, 0, 0, 36).Fill(Man, 30, 0, 36).Cream().Fill(Man, 34, 58, 36).Fill(Man, 64, 58, 36).Gold().Line("M80 8C96 14 98 30 90 42", 0, 0, 100, 8).Fill("M100 40L84 56 76 34Z"),
            ["bailiffs"] = g => g.Line("O24 32 18O72 74 18", 0, 0, 100, 9).Line("O44 50 4O53 58 4", 0, 0, 100, 5).Shade().Line("M34 36L42 44M56 62L64 70", 0, 0, 100, 3).Gold().Line("M54 14C74 10 90 20 90 34", 0, 0, 100, 8).Fill("M76 32L104 32 90 50Z"),
            ["pardon"] = g => g.Fill(Tomb, -4, 24, 76).Gold().Line("M82 96L82 28").Fill("M64 34L82 4 100 34Z"),
            ["nightmarket"] = g => g.Fill(Skull, 0, 0, 84).Shade().Fill("O74 72 32").Gold().Coin(74, 72, 26),
            ["headprice"] = g => g.Fill(Hat, 0, 4, 84).Gold().Line("M62 50L70 62", 0, 0, 100, 5).Fill("M58 62L82 56 100 74 86 98 62 92ZO74 68 4"),
            ["openstalls"] = g => g.Fill(Stall).Shade().Line("M28 8L24 32M50 8L50 32M72 8L76 32", 0, 0, 100, 6).Gold().Fill(Bottle, 24, 40, 26).Fill(Bottle, 50, 40, 26),
            ["hiredblades"] = g => g.Fill(Revolver, 0, 0, 88).Line("M50 50C48 66 60 66 64 58", 0, 0, 100, 4).Gold().Coin(24, 74, 22),
            ["armoredstall"] = g => g.Fill(IronWagon, 8, 34, 84).Line("M20 28L20 48M72 28L72 48", 0, 0, 100, 5).Fill("M12 2L82 2 90 28 4 28Z").Shade().Line("M30 4L27 26M47 4L47 26M64 4L67 26", 0, 0, 100, 6),
            // ---------- perks ----------
            ["belltower"] = g => g.Fill(Man, 0, 0, 44).Fill(Man, 52, 0, 44).Fill(Man, 0, 52, 44).Gold().Fill(Man, 52, 52, 44),
            ["bountyboard"] = g => g.Fill("M8 2L74 2 74 90 8 90ZM16 72L66 72 66 78 16 78Z").Shade().Fill(Hat, 16, 18, 50).Gold().Coin(76, 74, 23),
            ["wantedposters"] = g => g.Fill("M2 30L34 20 66 30 98 20 98 88 66 98 34 88 2 98Z").Shade().Line("M34 24L34 84M66 34L66 94", 0, 0, 100, 4).Line(Hat, 24, 6, 52, 9).Gold().Fill(Hat, 24, 6, 52).Fill("M42 40L58 40 50 56Z"),
            ["watertower"] = g => g.Fill(House, 0, 10, 84).Shade().Line("M62 58L36 92M54 34L88 62", 0, 0, 100, 24).Gold().Line("M66 56L40 94", 0, 0, 100, 9).Fill("M62 26L100 56 88 72 50 42Z"),
            ["lookout"] = g => g.Fill(Tower, 15, 31, 70).Gold().Eye(14, -2, 72),
            // ---------- the University's upgrades ----------
            ["gunnery1"] = g => g.Fill(Tower, -16, 2, 96).Gold().Fill("O88 28 11").Line("M60 22L70 22M60 34L70 34", 0, 0, 100, 6),
            ["gunnery2"] = g => g.Fill(Tower, -16, 2, 96).Gold().Fill("O88 16 11O88 48 11").Line("M60 10L70 10M60 22L70 22M60 42L70 42M60 54L70 54", 0, 0, 100, 6),
            ["spyglasses"] = g => g.Fill("M4 74L30 56 44 78 18 96ZM34 54L60 36 72 56 47 74ZM62 30L88 8 104 34 76 50Z").Gold().Line("M20 32L20 14M8 22L32 22", 0, 0, 100, 6),
            ["braces"] = g => g.Fill("M20 98L26 34 14 34 14 4 28 4 28 14 42 14 42 4 58 4 58 14 72 14 72 4 86 4 86 34 74 34 80 98Z").Shade().Line("M28 42L72 88M72 42L28 88", 0, 0, 100, 16).Gold().Line("M28 42L72 88M72 42L28 88", 0, 0, 100, 8),
            ["masonry"] = g => g.Fill(Bricks, 0, 0, 100).Shade().Line(Shield, 26, 0, 48, 10).Gold().Fill(Shield, 26, 0, 48),
            ["repaircrews"] = g => g.Fill("M70 4L62 22 74 34 94 26C98 44 84 56 68 52L30 94C22 102 6 90 14 78L56 38C50 20 58 8 70 4Z").Gold().Line("M34 38L86 92", 0, 0, 100, 10).Fill("M8 34L36 6 50 20 22 48Z"),
        };

        string id;

        /// <summary>The choice's own picture, or its play style's (<paramref name="style"/>) when it has none.</summary>
        public StyleIcon(string id, string style = null)
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("style-icon");
            generateVisualContent += ctx => Paint(ctx, contentRect, this.id);
            Set(Known(id) ? id : style);
        }

        public void Set(string id)
        {
            if (id == this.id) return;
            this.id = id;
            MarkDirtyRepaint();
        }

        /// <summary>Whether a choice has a picture of its own.</summary>
        public static bool Known(string id) { return id != null && Pictures.ContainsKey(id); }

        /// <summary>Draws a choice's picture into <paramref name="r"/> and says whether it has one.</summary>
        public static bool Paint(MeshGenerationContext ctx, Rect r, string id)
        {
            if (!Known(id)) return false;
            float size = Mathf.Min(r.width, r.height);
            Pictures[id](new Pen(ctx.painter2D, new Vector2(r.x + (r.width - size) * 0.5f, r.y + (r.height - size) * 0.5f), size / 100f).Cream());
            return true;
        }

        /// <summary>Draws the parts into the icon's square, 100 units a side.</summary>
        readonly struct Pen
        {
            readonly Painter2D p;
            readonly Vector2 origin;
            readonly float unit;

            public Pen(Painter2D painter, Vector2 at, float unit)
            {
                p = painter; origin = at; this.unit = unit;
                p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;
            }

            public Pen Cream() { return Ink(HudArt.Cream); }
            public Pen Dim() { return Ink(StyleIcon.Dull); }
            public Pen Gold() { return Ink(StyleIcon.Gold); }
            public Pen Shade() { return Ink(StyleIcon.Shade); }
            Pen Ink(Color c) { p.fillColor = p.strokeColor = c; return this; }

            public Pen Fill(string path, float x = 0, float y = 0, float width = 100) { Trace(path, x, y, width); p.Fill(FillRule.OddEven); return this; }

            public Pen Line(string path, float x = 0, float y = 0, float width = 100, float thick = 8)
            {
                p.lineWidth = Mathf.Max(1f, thick * unit);
                Trace(path, x, y, width);
                p.Stroke();
                return this;
            }

            // ---------- parts of more than one piece ----------

            /// <summary>"Walks with every squad": three soldiers at the foot.</summary>
            public Pen Squad() { return Dim().Fill(Man, 12, 70, 25).Fill(Man, 38, 70, 25).Fill(Man, 64, 70, 25); }
            /// <summary>"Comes more often": two gold arrows forward.</summary>
            public Pen Often() { return Shade().Line(Twice, 62, 62, 36, 14).Gold().Line(Twice, 62, 62, 36, 8); }
            public Pen Gun(float x, float y, float w) { return Line("M44 34L92 10M48 47L96 23M52 60L98 37", x, y, w, w * 0.08f).Fill("M8 46L42 28 56 58 22 76Z", x, y, w).Line(Wheel, x + w * 0.1f, y + w * 0.52f, w * 0.42f, w * 0.07f); }
            public Pen Fist(float x, float y, float w) { return Line("M24 40L24 52M42 36L42 52M60 36L60 52M78 40L78 52", x, y, w, w * 0.16f).Fill("M16 58L86 58 86 74C84 82 78 84 74 86L74 100 32 100 32 86C22 84 16 76 16 66Z", x, y, w).Shade().Line("M26 62L58 62", x, y, w, w * 0.2f).Cream().Line("M24 63L56 63", x, y, w, w * 0.12f); }
            public Pen Tree(float x, float y, float w) { return Fill(Heart + "M46 94L46 66 28 48 33 44 47 57 47 36 53 36 53 52 67 40 72 45 54 61 54 94Z", x, y, w).Fill("M44 90L56 90 60 125 40 125Z", x, y, w).Line("M20 122L80 122", x, y, w, 7); }
            public Pen Kettle(float x, float y, float w) { return Fill(Pot, x, y, w).Line("M4 20L96 20", x, y, w, 8); }
            public Pen Lamp(float x, float y, float w) { return Line("M36 18C36 -2 64 -2 64 18", x, y, w, 6).Fill(Lantern, x, y, w).Shade().Fill(Flame, x + w * 0.38f, y + w * 0.44f, w * 0.24f); }
            public Pen Hand(float x, float y, float w) { return Cream().Line("M40 46L20 30M44 38L36 10M52 36L52 4M60 38L68 10M64 46L82 26", x, y, w, 9 * w / 100f).Fill("M34 38L68 38C72 52 66 62 62 70L64 88 40 88 42 70C36 62 32 52 34 38Z", x, y, w).Gold().Fill("M0 98C12 80 26 82 38 84L66 84C78 82 90 82 100 98Z", x, y, w); }
            public Pen Eye(float x, float y, float w) { return Fill("M0 34C24 4 76 4 100 34C76 64 24 64 0 34ZO50 34 17O50 34 8", x, y, w); }
            public Pen Coin(float x, float y, float r) { return Fill("O" + (int)x + " " + (int)y + " " + (int)r).Shade().Line("O" + (int)x + " " + (int)y + " " + (int)(r * 0.6f), 0, 0, 100, 4); }

            void Trace(string path, float x, float y, float width)
            {
                float k = width * unit / 100f;
                var at = origin + new Vector2(x, y) * unit;
                char step = 'M';
                p.BeginPath();
                for (int i = 0; i < path.Length;)
                {
                    if (path[i] == ' ') { i++; continue; }
                    if (char.IsLetter(path[i])) step = path[i++];
                    if (step == 'Z') { p.ClosePath(); step = 'M'; continue; }
                    var a = at + Point(path, ref i) * k;
                    if (step == 'M') { p.MoveTo(a); step = 'L'; }
                    else if (step == 'L') p.LineTo(a);
                    else if (step == 'C') p.BezierCurveTo(a, at + Point(path, ref i) * k, at + Point(path, ref i) * k);
                    else { float radius = Number(path, ref i) * k; p.MoveTo(a + new Vector2(radius, 0f)); p.Arc(a, radius, 0f, 360f); p.ClosePath(); } // O
                }
            }

            static Vector2 Point(string path, ref int i) { float x = Number(path, ref i); return new Vector2(x, Number(path, ref i)); }

            static float Number(string path, ref int i)
            {
                while (path[i] == ' ') i++;
                bool minus = path[i] == '-';
                if (minus) i++;
                int n = 0;
                while (i < path.Length && char.IsDigit(path[i])) n = n * 10 + path[i++] - '0';
                return minus ? -n : n;
            }
        }
    }
}
