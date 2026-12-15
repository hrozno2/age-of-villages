using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // The UI draws with the game's own font sheet, and that sheet has room: the borrowed system sheet overflowed at
    // little more than the game's own character set and scrambled every text in every panel.
    public class GameFontTest
    {
        [UnityTest]
        public IEnumerator EveryPanelUsesTheGameFontAndItHasRoomToSpare()
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            var doc = Object.FindAnyObjectByType<UIDocument>();
            Assert.IsNotNull(doc, "the menu has a document");
            Assert.IsNotNull(doc.panelSettings.textSettings, "the panel has the game's text settings");
            Assert.AreSame(GameFont.Asset, doc.panelSettings.textSettings.defaultFontAsset, "the panel draws with the game font");

            // Far more characters than the game uses: Latin with accents, Greek, Cyrillic.
            var many = new System.Text.StringBuilder();
            for (int c = 0x21; c < 0x7f; c++) many.Append((char)c);
            for (int c = 0xa1; c < 0x250; c++) many.Append((char)c);
            for (int c = 0x391; c < 0x3ca; c++) many.Append((char)c);
            for (int c = 0x410; c < 0x450; c++) many.Append((char)c);
            var label = new Label(many.ToString());
            label.style.whiteSpace = WhiteSpace.Normal;
            doc.rootVisualElement.Add(label);
            for (int i = 0; i < 5; i++) yield return null;

            var font = GameFont.Asset;
            Assert.AreEqual(1, font.atlasTextures.Length, "everything fits on one sheet");
            Assert.Greater(font.glyphTable.Count, 500, "the flood of characters went onto the sheet");
            Assert.IsTrue(font.HasCharacters("Age of Villages 0123456789"), "plain text is still on the sheet");
            label.RemoveFromHierarchy();
        }
    }
}
