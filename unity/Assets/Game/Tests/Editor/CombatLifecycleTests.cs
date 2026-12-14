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
