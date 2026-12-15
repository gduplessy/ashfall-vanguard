#if UNITY_EDITOR
using NUnit.Framework;
using Ashfall.Sim;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem.EnhancedTouch;

namespace Ashfall.Tests
{
    public class CombatLifecycleTests
    {
        [Test]
        public void SameUnitWarningsUseDistinctMarchSlots()
        {
            var march = new[] { new SquadSetup { UnitId = "rig" }, new SquadSetup { UnitId = "rig" }, new SquadSetup { UnitId = "rig" } };
            Assert.AreEqual("RIG A", ArenaScreen.SquadCallSign(march, 0));
            Assert.AreEqual("RIG B", ArenaScreen.SquadCallSign(march, 1));
            Assert.AreEqual("RIG C", ArenaScreen.SquadCallSign(march, 2));

            march[1].UnitId = "brawler";
            Assert.AreEqual("BRAWLER", ArenaScreen.SquadCallSign(march, 1));
            Assert.AreEqual("RIG C", ArenaScreen.SquadCallSign(march, 2));
        }

        [TestCase(0f)]
        [TestCase(0.08f)]
        public void DisposingInactiveOverlayDoesNotResumeAnotherScreen(float scale)
        {
            float previous = Time.timeScale;
            var root = new GameObject("pause test", typeof(RectTransform));
            try
            {
                var overlay = new CombatPauseOverlay(root.transform, 0, () => true, () => { });
                Time.timeScale = scale;
                overlay.Open();
                Assert.IsFalse(overlay.IsOpen);
                overlay.Dispose();
                Assert.AreEqual(scale, Time.timeScale);
            }
            finally
            {
                Time.timeScale = previous;
                Object.DestroyImmediate(root);
            }
        }

        [TestCase(-1, 2)]
        [TestCase(1, 2)]
        [TestCase(-1, 0)]
        public void RoadblockDropsNearestVisibleFiguresAndKeepsTheirLights(int side, int lost)
        {
            var root = new GameObject("flank test");
            try
            {
                var screen = root.AddComponent<LaneScreen>();
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                FieldInfo Field(string name) => typeof(LaneScreen).GetField(name, flags);
                var figures = (System.Collections.Generic.List<SpriteRenderer>)Field("_figs").GetValue(screen);
                var lights = (SpriteRenderer[])Field("_shoulderLights").GetValue(screen);
                var order = (int[])Field("_figureAtRank").GetValue(screen);
                var x = new[] { 3f, -3f, 2f, -2f, 1f, -1f, 0f };
                foreach (float px in x)
                {
                    var figure = new GameObject("figure").AddComponent<SpriteRenderer>();
                    figure.transform.SetParent(root.transform, false);
                    figure.transform.position = new Vector3(px, 0f);
                    var light = new GameObject("light").AddComponent<SpriteRenderer>();
                    light.transform.SetParent(figure.transform, false);
                    order[figures.Count] = figures.Count;
                    lights[figures.Count] = light;
                    figures.Add(figure);
                }
                // The last two renderers are deliberately far from the impact.
                // A same-frame pickup can also cancel the entire visible loss.
                var original = figures.ToArray();
                Field("_roadblockEdge").SetValue(screen, new Vector2(3f * side, 0.5f));
                Field("_roadblockLosses").SetValue(screen, 2);
                typeof(LaneScreen).GetMethod("OpenFlank", flags).Invoke(screen, new object[] { x.Length, x.Length - lost });

                CollectionAssert.AreEqual(original, figures);
                CollectionAssert.AreEquivalent(new[] { 0, 1, 2, 3, 4, 5, 6 }, new System.ArraySegment<int>(order, 0, x.Length));
                Assert.AreEqual(0, Field("_roadblockLosses").GetValue(screen));
                for (int i = 0; i < x.Length; i++)
                {
                    Assert.AreSame(figures[i].transform, lights[i].transform.parent);
                    if (lost == 0) Assert.AreEqual(i, order[i]);
                    else Assert.AreEqual(i >= x.Length - lost, side * figures[order[i]].transform.position.x >= 2f);
                }
            }
            finally { Object.DestroyImmediate(root); }
        }

        [TestCase(typeof(LaneScreen))]
        [TestCase(typeof(ArenaScreen))]
        public void BattleBalancesEnhancedTouchSubscription(System.Type screen)
        {
            bool initial = EnhancedTouchSupport.enabled;
            var go = new GameObject("touch test");
            try
            {
                var battle = go.AddComponent(screen);
                // SendMessage asserts on runtime-only components outside Play Mode.
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var enable = screen.GetMethod("OnEnable", flags);
                var disable = screen.GetMethod("OnDisable", flags);
                Assert.NotNull(enable);
                Assert.NotNull(disable);
                enable.Invoke(battle, null);
                try { Assert.IsTrue(EnhancedTouchSupport.enabled); }
                finally { disable.Invoke(battle, null); }
                Assert.AreEqual(initial, EnhancedTouchSupport.enabled);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
#endif
