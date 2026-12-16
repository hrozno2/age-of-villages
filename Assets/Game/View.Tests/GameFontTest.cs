using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // The UI draws with the game's own font sheets, they have room, every character the game writes is on them, and the
    // text really reaches the screen (counted in pixels): the borrowed system sheet once overflowed and scrambled every
    // text, and a sheet whose GPU copy lost its glyphs drew nothing at all while every label still held its text.
    public class GameFontTest
    {
        /// <summary>Every character in the game's string literals (code outside tests and editor tools) and in defs.json.</summary>
        public static string GameCharacters()
        {
            var set = new SortedSet<char>();
            var literal = new Regex("\"((?:[^\"\\\\\\n]|\\\\.)*)\"");
            string game = Path.Combine(Application.dataPath, "Game");
            foreach (var file in Directory.GetFiles(game, "*.cs", SearchOption.AllDirectories))
            {
                string f = file.Replace('\\', '/');
                if (f.Contains("/View.Tests/") || f.Contains("/Sim.Tests/") || f.Contains("/Editor/") || f.Contains("Tests/")) continue;
                foreach (System.Text.RegularExpressions.Match m in literal.Matches(File.ReadAllText(file)))
                    foreach (char c in Regex.Unescape(m.Groups[1].Value)) if (c >= 0x20) set.Add(c);
            }
            foreach (char c in File.ReadAllText(Path.Combine(game, "Data", "Resources", "defs.json"))) if (c >= 0x20) set.Add(c);
            var sb = new StringBuilder();
            foreach (char c in set) sb.Append(c);
            return sb.ToString();
        }

        /// <summary>Characters of <paramref name="chars"/> that neither of the game's own sheets holds.</summary>
        public static string NotOnOurSheets(string chars)
        {
            var missing = new StringBuilder();
            var sym = GameFont.SymbolAsset;
            foreach (char c in chars)
            {
                if (char.IsSurrogate(c) || c == ' ' || c == '​') continue;
                bool ours = GameFont.Asset.characterLookupTable.ContainsKey(c) || (sym != null && sym.characterLookupTable.ContainsKey(c));
                if (!ours) missing.Append(c).Append(" U+").Append(((int)c).ToString("X4")).Append("  ");
            }
            return missing.ToString();
        }

        /// <summary>Fails unless each of the game's sheets has room: at most nine tenths of its sheets used, or it can add more.</summary>
        public static void AssertRoom(FontAsset font)
        {
            if (font == null) return;
            long used = 0;
            if (FontProbe.Get(font, "usedGlyphRects") is List<UnityEngine.TextCore.GlyphRect> rects)
                foreach (var r in rects) used += (long)r.width * r.height;
            double fill = (double)used / ((long)font.atlasWidth * font.atlasHeight * Mathf.Max(1, font.atlasTextures.Length));
            Assert.IsTrue(font.isMultiAtlasTexturesEnabled, font.name + " can add sheets when one is full");
            Assert.Less(fill, 0.9, font.name + " is " + fill.ToString("P0") + " full");
        }

        static IEnumerator Flood(UIDocument doc, string chars)
        {
            var label = new Label(chars);
            label.style.whiteSpace = WhiteSpace.Normal;
            var bold = new Label(chars);
            bold.style.whiteSpace = WhiteSpace.Normal;
            bold.style.unityFontStyleAndWeight = FontStyle.Bold;
            doc.rootVisualElement.Add(label);
            doc.rootVisualElement.Add(bold);
            for (int i = 0; i < 5; i++) yield return null;
            label.RemoveFromHierarchy();
            bold.RemoveFromHierarchy();
        }

        [UnityTest]
        public IEnumerator EveryPanelUsesTheGameFontAndItHasRoomToSpare()
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            var doc = Object.FindAnyObjectByType<UIDocument>();
            Assert.IsNotNull(doc, "the menu has a document");
            Assert.AreSame(GameFont.Settings, doc.panelSettings.textSettings, "the panel has the game's text settings");
            Assert.AreSame(GameFont.Asset, doc.panelSettings.textSettings.defaultFontAsset, "the panel draws with the game font");
            yield return TextPixels.AssertDraws(doc, "on the menu");

            // Every character the game writes, then far more than it uses: Latin with accents, Greek, Cyrillic.
            string game = GameCharacters();
            yield return Flood(doc, game);
            Assert.IsEmpty(NotOnOurSheets(game), "every character the game writes is on the game's own sheets");
            var many = new StringBuilder();
            for (int c = 0x21; c < 0x7f; c++) many.Append((char)c);
            for (int c = 0xa1; c < 0x250; c++) many.Append((char)c);
            for (int c = 0x391; c < 0x3ca; c++) many.Append((char)c);
            for (int c = 0x410; c < 0x450; c++) many.Append((char)c);
            yield return Flood(doc, many.ToString());
            Assert.Greater(GameFont.Asset.characterLookupTable.Count, 500, "the flood of characters went onto the sheet");
            AssertRoom(GameFont.Asset);
            AssertRoom(GameFont.SymbolAsset);
            yield return TextPixels.AssertDraws(doc, "on the menu after the flood");

            // A scene load and back keeps the same sheets and the text still draws.
            var font = GameFont.Asset;
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return null; yield return null;
            var hud = Object.FindAnyObjectByType<HudController>().GetComponent<UIDocument>();
            Assert.AreSame(GameFont.Settings, hud.panelSettings.textSettings, "the match panel has the game's text settings");
            yield return TextPixels.AssertDraws(hud, "in the match");
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            Assert.AreSame(font, GameFont.Asset, "a scene load keeps the sheet");
            yield return TextPixels.AssertDraws(Object.FindAnyObjectByType<UIDocument>(), "on the menu again");
        }

        [UnityTest]
        public IEnumerator TheSymbolsComeFromTheGamesOwnSheet()
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            var sym = GameFont.SymbolAsset;
            if (sym == null) Assert.Ignore("no symbol font installed here (" + string.Join(", ", GameFont.SymbolFonts) + ")");
            foreach (char c in GameFont.Symbols)
                Assert.IsTrue(sym.characterLookupTable.ContainsKey(c), "the symbol sheet holds " + c);
            Assert.Contains(sym, GameFont.Asset.fallbackFontAssetTable, "the letters fall back to the game's symbol sheet");
            Assert.Contains(sym, GameFont.Settings.fallbackFontAssets, "the panels fall back to the game's symbol sheet");
            var doc = Object.FindAnyObjectByType<UIDocument>();
            int lit = 0;
            yield return TextPixels.Count(doc, "★★★ ◆◆◇ ✔ ✓", n => lit = n);
            Assert.Greater(lit, TextPixels.Enough, "the symbols draw");
        }

        // What the blank captures looked like: panels, frames and buttons drawn, every glyph missing. A sheet whose GPU
        // copy loses its glyphs never gets them back (glyphs are sent one by one as they are added), so the game looks
        // for that and makes the sheets anew, and every text already on screen draws again.
        [UnityTest]
        public IEnumerator ASheetThatLostItsGlyphsIsMadeAnewAndEveryTextDrawsAgain()
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            var doc = Object.FindAnyObjectByType<UIDocument>();
            var shown = TextPixels.Show(doc, TextPixels.Probe);
            int before = 0;
            yield return TextPixels.Measure(doc, shown, n => before = n);
            Assert.Greater(before, TextPixels.Enough, "the text draws to begin with");
            Assert.IsFalse(GameFont.CheckSheets(), "a healthy sheet is left alone");

            var sheet = GameFont.Asset.atlasTexture;
            var empty = new Texture2D(sheet.width, sheet.height, sheet.format, false);
            empty.SetPixelData(new byte[sheet.width * sheet.height * (sheet.format == TextureFormat.Alpha8 ? 1 : 4)], 0);
            empty.Apply();
            Graphics.CopyTexture(empty, sheet); // only the GPU copy
            Object.Destroy(empty);
            int lost = 0;
            yield return TextPixels.Measure(doc, shown, n => lost = n);
            Assert.Less(lost, TextPixels.Enough, "with its glyphs gone from the GPU the sheet draws nothing");

            int rebuilds = GameFont.Rebuilds;
            LogAssert.Expect(LogType.Log, new Regex("Game font: .*made the font sheets anew"));
            Assert.IsTrue(GameFont.CheckSheets(), "the check finds the empty sheet");
            Assert.AreEqual(rebuilds + 1, GameFont.Rebuilds);
            Assert.AreSame(GameFont.Settings, doc.panelSettings.textSettings, "the panel has the new sheets");
            int after = 0;
            yield return TextPixels.Measure(doc, shown, n => after = n);
            Assert.Greater(after, TextPixels.Enough, "the text that was already on screen draws again");
            shown.RemoveFromHierarchy();
            yield return TextPixels.AssertDraws(doc, "after the rebuild");
        }
    }
}
