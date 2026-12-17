using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using CyberWizard.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace CyberWizard.Tests
{
    /// <summary>
    /// WebGL 沒有系統字型可借，文字必須使用專案自帶、含中文的遊戲字型（GameFont）。
    /// </summary>
    public sealed class GameFontEditModeTests
    {
        private static readonly Regex StringLiteral = new Regex("\"(?:\\\\.|[^\"\\\\\\n])*\"");
        private static readonly Regex UnicodeEscape = new Regex(@"\\u([0-9A-Fa-f]{4})");

        [Test]
        public void GameFont_LoadsTheBundledChineseFont()
        {
            var font = GameFont.Default;
            Assert.That(font, Is.Not.Null);
            Assert.That(AssetDatabase.GetAssetPath(font), Is.EqualTo("Assets/Resources/" + GameFont.ResourcePath + ".ttf"),
                "應使用專案自帶的字型，不是內建字型。");
            Assert.That(font.dynamic, Is.True);
        }

        [Test]
        public void BuildScenes_AllUiTextUsesTheGameFont()
        {
            var expected = GameFont.Default;
            var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToList();
            Assert.That(scenes, Is.Not.Empty);
            var checkedTexts = 0;
            try
            {
                checkedTexts = CheckScenes(scenes, expected);
            }
            finally
            {
                // 換回空場景，避免開著的關卡（地形、碰撞）影響之後的 EditMode 測試。
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }

            Assert.That(checkedTexts, Is.GreaterThan(0));
        }

        private static int CheckScenes(List<string> scenes, Font expected)
        {
            var checkedTexts = 0;
            foreach (var path in scenes)
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (var text in root.GetComponentsInChildren<Text>(true))
                    {
                        Assert.That(text.font, Is.SameAs(expected), $"{path}：{text.name} 的字型應為遊戲字型（內建字型在 WebGL 上沒有中文）。");
                        checkedTexts++;
                    }

                    foreach (var mesh in root.GetComponentsInChildren<TextMesh>(true))
                    {
                        Assert.That(mesh.font, Is.SameAs(expected), $"{path}：{mesh.name} 的字型應為遊戲字型。");
                    }
                }
            }

            return checkedTexts;
        }

        /// <summary>
        /// 字型是精簡過的子集；新增文字後若本測試失敗，重新執行 Tools/Fonts/build_cjk_font.py。
        /// 檢查範圍：程式中的字串常值、場景與資料資產中的文字、StreamingAssets 的關卡資料。
        /// </summary>
        [Test]
        public void GameFont_CoversAllProjectText()
        {
            var characters = new HashSet<char>();
            foreach (var file in Directory.GetFiles("Assets/Scripts", "*.cs", SearchOption.AllDirectories))
            {
                foreach (Match literal in StringLiteral.Matches(File.ReadAllText(file, Encoding.UTF8)))
                {
                    AddNonAscii(characters, literal.Value);
                }
            }

            var dataFiles = Directory.GetFiles("Assets/Scenes", "*.unity")
                .Concat(Directory.GetFiles("Assets/Data", "*.asset", SearchOption.AllDirectories))
                .Concat(Directory.GetFiles("Assets/StreamingAssets", "*.json", SearchOption.AllDirectories));
            foreach (var file in dataFiles)
            {
                var content = File.ReadAllText(file, Encoding.UTF8);
                AddNonAscii(characters, content);
                foreach (Match escape in UnicodeEscape.Matches(content))
                {
                    var value = (char)System.Convert.ToInt32(escape.Groups[1].Value, 16);
                    if (value >= 0x80)
                    {
                        characters.Add(value);
                    }
                }
            }

            Assert.That(characters.Count, Is.GreaterThan(50), "應掃描到專案中的中文字。");
            var font = GameFont.Default;
            var missing = characters.Where(character => !font.HasCharacter(character)).OrderBy(character => character).ToList();
            Assert.That(missing, Is.Empty,
                "遊戲字型缺少這些字，請重新執行 Tools/Fonts/build_cjk_font.py：" + new string(missing.ToArray()));
        }

        private static void AddNonAscii(HashSet<char> characters, string text)
        {
            foreach (var character in text)
            {
                if (character >= 0x80 && !char.IsSurrogate(character))
                {
                    characters.Add(character);
                }
            }
        }
    }
}
