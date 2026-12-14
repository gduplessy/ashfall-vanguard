#if UNITY_EDITOR
using NUnit.Framework;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem.EnhancedTouch;

namespace Ashfall.Tests
{
    public class CombatLifecycleTests
    {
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
