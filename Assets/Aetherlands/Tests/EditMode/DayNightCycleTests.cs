using System.Collections.Generic;
using Aetherlands.Coast;
using NUnit.Framework;
using UnityEngine;

namespace Aetherlands.Coast.EditTests
{
    public sealed class DayNightCycleTests
    {
        [Test]
        public void ClassifyPhase_MapsAllFourPhasesAndWrapsOutOfRangeHours()
        {
            // Dawn: 5.0 .. < 7.5
            Assert.AreEqual(DayPhase.Dawn, DayNightCycleController.ClassifyPhase(5.0f));
            Assert.AreEqual(DayPhase.Dawn, DayNightCycleController.ClassifyPhase(6.25f));
            Assert.AreEqual(DayPhase.Dawn, DayNightCycleController.ClassifyPhase(7.49f));

            // Day: 7.5 .. < 17.0
            Assert.AreEqual(DayPhase.Day, DayNightCycleController.ClassifyPhase(7.5f));
            Assert.AreEqual(DayPhase.Day, DayNightCycleController.ClassifyPhase(10.5f));
            Assert.AreEqual(DayPhase.Day, DayNightCycleController.ClassifyPhase(16.99f));

            // Sunset: 17.0 .. < 19.5
            Assert.AreEqual(DayPhase.Sunset, DayNightCycleController.ClassifyPhase(17.0f));
            Assert.AreEqual(DayPhase.Sunset, DayNightCycleController.ClassifyPhase(18.25f));
            Assert.AreEqual(DayPhase.Sunset, DayNightCycleController.ClassifyPhase(19.49f));

            // Night: 19.5 .. 24.0 and 0.0 .. < 5.0
            Assert.AreEqual(DayPhase.Night, DayNightCycleController.ClassifyPhase(19.5f));
            Assert.AreEqual(DayPhase.Night, DayNightCycleController.ClassifyPhase(22.0f));
            Assert.AreEqual(DayPhase.Night, DayNightCycleController.ClassifyPhase(0.0f));
            Assert.AreEqual(DayPhase.Night, DayNightCycleController.ClassifyPhase(4.99f));

            // Wrapped hours
            Assert.AreEqual(DayPhase.Night, DayNightCycleController.ClassifyPhase(-2.0f)); // 22:00
            Assert.AreEqual(DayPhase.Night, DayNightCycleController.ClassifyPhase(26.0f)); // 02:00
            Assert.AreEqual(DayPhase.Dawn, DayNightCycleController.ClassifyPhase(30.0f));  // 06:00
        }

        [Test]
        public void ComputeNightFactor_ReturnsZeroAtNoonOneAtMidnightAndSmoothRampsAtDawnAndSunset()
        {
            // Midday plateau (8.0 .. 16.5) -> 0
            Assert.AreEqual(0f, DayNightCycleController.ComputeNightFactor(8.0f), 1e-4f);
            Assert.AreEqual(0f, DayNightCycleController.ComputeNightFactor(12.0f), 1e-4f);
            Assert.AreEqual(0f, DayNightCycleController.ComputeNightFactor(16.5f), 1e-4f);

            // Midnight plateau (20.5 .. 4.5) -> 1
            Assert.AreEqual(1f, DayNightCycleController.ComputeNightFactor(20.5f), 1e-4f);
            Assert.AreEqual(1f, DayNightCycleController.ComputeNightFactor(0.0f), 1e-4f);
            Assert.AreEqual(1f, DayNightCycleController.ComputeNightFactor(4.5f), 1e-4f);

            // Smooth sunset ramp (16.5 .. 20.5)
            float sunsetEarly = DayNightCycleController.ComputeNightFactor(17.5f);
            float sunsetMid = DayNightCycleController.ComputeNightFactor(18.5f);
            float sunsetLate = DayNightCycleController.ComputeNightFactor(19.5f);
            Assert.Greater(sunsetEarly, 0f);
            Assert.AreEqual(0.5f, sunsetMid, 1e-4f);
            Assert.Less(sunsetLate, 1f);
            Assert.Greater(sunsetMid, sunsetEarly);
            Assert.Greater(sunsetLate, sunsetMid);

            // Smooth dawn ramp (4.5 .. 8.0)
            float dawnEarly = DayNightCycleController.ComputeNightFactor(5.25f);
            float dawnMid = DayNightCycleController.ComputeNightFactor(6.25f);
            float dawnLate = DayNightCycleController.ComputeNightFactor(7.25f);
            Assert.Less(dawnEarly, 1f);
            Assert.AreEqual(0.5f, dawnMid, 1e-4f);
            Assert.Greater(dawnLate, 0f);
            Assert.Less(dawnMid, dawnEarly);
            Assert.Less(dawnLate, dawnMid);
        }

        [Test]
        public void FormatClock_FormatsHoursAndMinutesAndWrapsCleanly()
        {
            Assert.AreEqual("10:30", DayNightCycleController.FormatClock(10.5f));
            Assert.AreEqual("00:00", DayNightCycleController.FormatClock(0f));
            Assert.AreEqual("23:45", DayNightCycleController.FormatClock(23.75f));
            Assert.AreEqual("00:00", DayNightCycleController.FormatClock(24f));
            Assert.AreEqual("22:00", DayNightCycleController.FormatClock(-2f));
            Assert.AreEqual("02:30", DayNightCycleController.FormatClock(26.5f));
        }

        [Test]
        public void SetTimeOfDay_WrapsHoursFiresOnPhaseChangedAndResetsGlobalsOnDestroy()
        {
            var receivedPhases = new List<DayPhase>();
            void Handler(DayPhase phase) => receivedPhases.Add(phase);
            DayNightCycleController.OnPhaseChanged += Handler;

            GameObject go = new GameObject("Test_DayNightCycleController");
            try
            {
                DayNightCycleController controller = go.AddComponent<DayNightCycleController>();
                Assert.AreEqual(10.5f, controller.TimeOfDayHours, 1e-4f);
                Assert.AreEqual(DayPhase.Day, controller.CurrentPhase);

                // Negative wrap: -2 -> 22 (Night)
                controller.SetTimeOfDay(-2f);
                Assert.AreEqual(22f, controller.TimeOfDayHours, 1e-4f);
                Assert.AreEqual(DayPhase.Night, controller.CurrentPhase);
                Assert.AreEqual(1f, controller.NightFactor, 1e-4f);
                Assert.AreEqual(1f, Shader.GetGlobalFloat(DayNightCycleController.NightFactorShaderId), 1e-4f);
                Assert.AreEqual(1, receivedPhases.Count);
                Assert.AreEqual(DayPhase.Night, receivedPhases[0]);

                // Positive wrap: 26 -> 2 (still Night -> no duplicate event)
                controller.SetTimeOfDay(26f);
                Assert.AreEqual(2f, controller.TimeOfDayHours, 1e-4f);
                Assert.AreEqual(DayPhase.Night, controller.CurrentPhase);
                Assert.AreEqual(1, receivedPhases.Count);

                // Transition through Dawn -> Day -> Sunset
                controller.SetTimeOfDay(6.0f);
                controller.SetTimeOfDay(12.0f);
                controller.SetTimeOfDay(18.0f);

                Assert.AreEqual(4, receivedPhases.Count);
                Assert.AreEqual(DayPhase.Dawn, receivedPhases[1]);
                Assert.AreEqual(DayPhase.Day, receivedPhases[2]);
                Assert.AreEqual(DayPhase.Sunset, receivedPhases[3]);
            }
            finally
            {
                DayNightCycleController.OnPhaseChanged -= Handler;
                DayNightCycleController.ResetGlobalShaderDefaults();
                Object.DestroyImmediate(go);
            }

            // Globals must reset cleanly when controller is destroyed
            Assert.AreEqual(0f, Shader.GetGlobalFloat(DayNightCycleController.NightFactorShaderId), 1e-4f);
            Assert.AreEqual(Color.white, Shader.GetGlobalColor(DayNightCycleController.SpriteLightTintShaderId));
        }

        [Test]
        public void ApplyCurrentTimeImmediate_ScalesPointLightIntensityHigherAtNightThanNoon()
        {
            GameObject lightGo = new GameObject("Test_PointLight");
            GameObject controllerGo = null;
            try
            {
                Light pointLight = lightGo.AddComponent<Light>();
                pointLight.type = LightType.Point;
                pointLight.intensity = 2.0f;

                controllerGo = new GameObject("Test_DayNightCycleController_LightScale");
                DayNightCycleController controller = controllerGo.AddComponent<DayNightCycleController>();

                controller.SetTimeOfDay(12.0f);
                float noonIntensity = pointLight.intensity;
                Assert.AreEqual(0.90f, noonIntensity, 0.02f);

                controller.SetTimeOfDay(0.0f);
                float nightIntensity = pointLight.intensity;
                Assert.AreEqual(3.70f, nightIntensity, 0.02f);
                Assert.Greater(nightIntensity, noonIntensity);
            }
            finally
            {
                if (controllerGo != null)
                {
                    Object.DestroyImmediate(controllerGo);
                }

                Object.DestroyImmediate(lightGo);
            }
        }
    }
}
