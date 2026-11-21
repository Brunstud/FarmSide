using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarmSide.Menu.Tests
{
    // EditMode tests for the M7 Revealed set dressing, landmark placement and Kuri's night fill.
    public sealed class MenuM7RevealedTests
    {
        MenuConfig config;
        GameObject root;

        [SetUp]
        public void SetUp()
        {
            config = ScriptableObject.CreateInstance<MenuConfig>();
            root = new GameObject("Menu Test Root");
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(config);
        }

        GameObject Child(string name)
        {
            var item = new GameObject(name);
            item.transform.SetParent(root.transform, false);
            return item;
        }

        TextMeshPro Text(string name) => Child(name).AddComponent<TextMeshPro>();

        [Test]
        public void RevealedPropsFollowTheTitleMode()
        {
            var erased = Text("Erased Title");
            var cup = Child("Second Teacup");
            var chalk = Child("Revealed Chalk");
            var initialOnly = Child("Initial Only");
            var props = Child("Props").AddComponent<MenuRevealedProps>();
            props.Configure(config, new[] { erased.gameObject, cup, chalk }, new[] { initialOnly }, erased);

            props.Apply(MenuTitleMode.Revealed);
            Assert.IsTrue(erased.gameObject.activeSelf && cup.activeSelf && chalk.activeSelf);
            Assert.IsFalse(initialOnly.activeSelf);
            Assert.AreEqual(config.initialTitle, erased.text, "the wiped title is the Initial one");

            props.Apply(MenuTitleMode.Initial);
            Assert.IsFalse(erased.gameObject.activeSelf || cup.activeSelf || chalk.activeSelf);
            Assert.IsTrue(initialOnly.activeSelf);
            Assert.AreEqual(MenuTitleMode.Initial, props.Mode);
        }

        [Test]
        public void SetTitleModeDrivesTextsButtonAndProps()
        {
            var title = Text("Title");
            var subtitle = Text("Subtitle");
            var project = Text("Project");
            var startRoot = Child("Start Button");
            startRoot.AddComponent<BoxCollider>();
            var start = startRoot.AddComponent<MenuButton>();
            var face = new GameObject("Face");
            face.transform.SetParent(startRoot.transform, false);
            var label = new GameObject("Label").AddComponent<TextMeshPro>();
            label.transform.SetParent(face.transform, false);
            start.Configure(MenuButton.Command.Start, label, label.GetComponent<MeshRenderer>(), null, null, null);

            var cup = Child("Second Teacup");
            var props = Child("Props").AddComponent<MenuRevealedProps>();
            props.Configure(config, new[] { cup }, new GameObject[0], null);

            var controller = root.AddComponent<MenuController>();
            controller.Configure(config, Child("Home"), Child("Settings"), Child("Credits"), title, subtitle, project, null,
                start, null, null, null, null);
            var references = new SerializedObject(controller);
            references.FindProperty("revealedProps").objectReferenceValue = props;
            references.ApplyModifiedPropertiesWithoutUndo();

            MenuTitleMode? raised = null;
            controller.TitleModeChanged += mode => raised = mode;
            controller.SetTitleMode(MenuTitleMode.Revealed);
            Assert.AreEqual("FarmSide", title.text);
            Assert.AreEqual("A Tribute to MiSide", subtitle.text);
            Assert.IsFalse(project.gameObject.activeSelf);
            Assert.AreEqual("Restart", label.text);
            Assert.IsTrue(cup.activeSelf);
            Assert.AreEqual(MenuTitleMode.Revealed, raised);

            controller.SetTitleMode(MenuTitleMode.Initial);
            Assert.AreEqual("Sunshine Farm", title.text);
            Assert.AreEqual("a cozy farm life sim", subtitle.text);
            Assert.AreEqual("CS 417 Project", project.text);
            Assert.IsTrue(project.gameObject.activeSelf);
            Assert.AreEqual("Start", label.text);
            Assert.IsFalse(cup.activeSelf);
        }

        [Test]
        public void RevealedTitleMovesDownGrowsAndTurnsWarmYellow()
        {
            var title = Text("Title");
            var subtitle = Text("Subtitle");
            var initial = new MenuRevealedProps.TextLayout { position = new Vector3(0f, 0.175f, 0f), size = 0.85f, color = config.chalk, box = new Vector2(0.58f, 0.11f) };
            var revealed = new MenuRevealedProps.TextLayout
            {
                position = initial.position + Vector3.down * MenuSceneBuilder.RevealedTitleDrop,
                size = initial.size * config.revealedTitleScale,
                color = config.revealedTitleColor,
                box = new Vector2(0.72f, 0.145f),
            };
            var subInitial = new MenuRevealedProps.TextLayout { position = new Vector3(0f, 0.075f, 0f), size = 0.42f, color = config.chalk, box = new Vector2(0.58f, 0.06f) };
            var subRevealed = new MenuRevealedProps.TextLayout
            {
                position = revealed.position + Vector3.down * MenuSceneBuilder.RevealedSubtitleDrop,
                size = config.revealedSubtitleSize,
                color = config.chalk,
                box = new Vector2(0.6f, 0.05f),
            };
            var props = Child("Props").AddComponent<MenuRevealedProps>();
            props.Configure(config, new GameObject[0], new GameObject[0], null);
            props.ConfigureTitles(title, subtitle, initial, revealed, subInitial, subRevealed);

            props.Apply(MenuTitleMode.Revealed);
            Assert.AreEqual(revealed.position, title.rectTransform.localPosition);
            Assert.GreaterOrEqual(title.fontSizeMax, initial.size * 1.3f - 1e-4f);
            Assert.AreEqual(config.revealedTitleColor, title.color);
            Assert.Less(subtitle.rectTransform.localPosition.y, title.rectTransform.localPosition.y, "the tribute sits under FarmSide");
            Assert.Less(subtitle.fontSizeMax, title.fontSizeMax);
            Assert.IsFalse(props.ShowsInitialLayout);

            props.Apply(MenuTitleMode.Initial);
            Assert.AreEqual(initial.position, title.rectTransform.localPosition);
            Assert.AreEqual(initial.size, title.fontSizeMax, 1e-4f);
            Assert.AreEqual(config.chalk, title.color);
            Assert.IsTrue(props.ShowsInitialLayout);
        }

        [Test]
        public void FarmLifePlankReplacesTheFreshTodayTag()
        {
            var tag = Child("Fresh Tag");
            var tagText = Child("Fresh Tag Text");
            var adapter = Child("Farm Stand").AddComponent<MenuStandAdapter>();
            adapter.Configure(config, null, new Transform[0], new Transform[0], new Transform[0], new Transform[0],
                new[] { tag, tagText }, new GameObject[0], 0.1f);

            adapter.SetFarmLifeSlot(true);
            Assert.IsFalse(tag.activeSelf || tagText.activeSelf, "the plank takes the tag's place");
            adapter.SetFarmLifeSlot(false);
            Assert.IsTrue(tag.activeSelf && tagText.activeSelf, "Initial keeps the decorative tag");
        }

        static float Azimuth(float x, float z) => Mathf.Atan2(x, z) * Mathf.Rad2Deg;

        [Test]
        public void ManorIsVisibleWithASmallHeadTurnAndClearOfTheStand()
        {
            // Signboard plus posts, and Kuri with a generous body radius, as seen from the spawn.
            float signLeft = Azimuth(config.signboardPosition.x - config.signboardSize.x * 0.5f - 0.07f, config.signboardPosition.z);
            float signRight = Azimuth(config.signboardPosition.x + config.signboardSize.x * 0.5f + 0.07f, config.signboardPosition.z);
            var kuri = new Vector2(config.standKuriPosition.x, config.standKuriPosition.z);
            float kuriCentre = Azimuth(kuri.x, kuri.y), kuriHalf = Mathf.Atan(0.3f / kuri.magnitude) * Mathf.Rad2Deg;

            float manorHalf = Mathf.Atan(11.4f / config.manorPlacement.y) * Mathf.Rad2Deg;
            float manorLeft = config.manorPlacement.x - manorHalf, manorRight = config.manorPlacement.x + manorHalf;
            Assert.GreaterOrEqual(manorHalf * 2f, 2f, "wide enough to read as a house");
            Assert.LessOrEqual(Mathf.Max(Mathf.Abs(manorLeft), Mathf.Abs(manorRight)), 60f, "within a small head turn");
            Assert.IsTrue(manorRight < signLeft || manorLeft > signRight, "clear of the signboard and posts");
            Assert.IsTrue(manorRight < kuriCentre - kuriHalf || manorLeft > kuriCentre + kuriHalf, "clear of Kuri");

            float millHalf = Mathf.Atan(6.6f / config.windmillPlacement.y) * Mathf.Rad2Deg;
            Assert.Greater(config.windmillPlacement.x - millHalf, kuriCentre + kuriHalf, "windmill sails clear of Kuri");
            Assert.LessOrEqual(config.windmillPlacement.x + millHalf, 60f);
        }

        [Test]
        public void RoadEndsAtTheManor()
        {
            var end = config.roadPoints[config.roadPoints.Length - 1];
            Assert.AreEqual(config.manorPlacement.x, Azimuth(end.x, end.y), 3f);
        }

        [Test]
        public void KuriNightFillOnlyAddsAtNight()
        {
            var probe = new SphericalHarmonicsL2();
            var ambient = new Color(0.05f, 0.07f, 0.13f);
            probe.AddAmbientLight(ambient);
            var fill = config.kuriNightFill;
            var directions = new[] { Vector3.up, Vector3.forward, Vector3.left };
            var results = new Color[directions.Length];

            MenuKuriLook.WithFill(probe, fill, 0f).Evaluate(directions, results);
            foreach (var result in results) Assert.AreEqual(ambient.b, result.b, 1e-3f, "no change by day");

            MenuKuriLook.WithFill(probe, fill, 1f).Evaluate(directions, results);
            foreach (var result in results)
            {
                Assert.AreEqual(ambient.r + fill.linear.r, result.r, 1e-3f);
                Assert.AreEqual(ambient.g + fill.linear.g, result.g, 1e-3f);
            }
        }
    }
}
