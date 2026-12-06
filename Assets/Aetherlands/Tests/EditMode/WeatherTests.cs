using System.Collections.Generic;
using Aetherlands.Coast;
using NUnit.Framework;
using UnityEngine;

namespace Aetherlands.Coast.EditTests
{
    public sealed class WeatherTests
    {
        private readonly List<GameObject> _createdObjects = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _createdObjects.Count; i++)
            {
                if (_createdObjects[i] != null)
                {
                    Object.DestroyImmediate(_createdObjects[i]);
                }
            }

            _createdObjects.Clear();
            WeatherController.ResetGlobalShaderDefaults();
        }

        private WeatherController CreateController(string name)
        {
            GameObject go = new GameObject(name);
            _createdObjects.Add(go);
            return go.AddComponent<WeatherController>();
        }

        [Test]
        public void SetWeather_UpdatesCurrentWeatherRainIntensityIsAetherStormAndGlobalShader()
        {
            WeatherController controller = CreateController("Test_Weather_AllKinds");

            Assert.AreEqual(WeatherKind.Clear, controller.CurrentWeather);
            Assert.AreEqual(0f, controller.RainIntensity, 1e-4f);
            Assert.IsFalse(controller.IsAetherStorm);

            controller.SetWeather(WeatherKind.CoastalFog);
            Assert.AreEqual(WeatherKind.CoastalFog, controller.CurrentWeather);
            Assert.AreEqual(0.15f, controller.RainIntensity, 1e-4f);
            Assert.IsFalse(controller.IsAetherStorm);
            Assert.AreEqual(0.15f, Shader.GetGlobalFloat(WeatherController.RainIntensityShaderId), 1e-4f);

            controller.SetWeather(WeatherKind.Rain);
            Assert.AreEqual(WeatherKind.Rain, controller.CurrentWeather);
            Assert.AreEqual(0.75f, controller.RainIntensity, 1e-4f);
            Assert.IsFalse(controller.IsAetherStorm);
            Assert.AreEqual(0.75f, Shader.GetGlobalFloat(WeatherController.RainIntensityShaderId), 1e-4f);

            controller.SetWeather(WeatherKind.AetherStorm);
            Assert.AreEqual(WeatherKind.AetherStorm, controller.CurrentWeather);
            Assert.AreEqual(1.0f, controller.RainIntensity, 1e-4f);
            Assert.IsTrue(controller.IsAetherStorm);
            Assert.AreEqual(1.0f, Shader.GetGlobalFloat(WeatherController.RainIntensityShaderId), 1e-4f);

            controller.SetWeather(WeatherKind.Clear);
            Assert.AreEqual(WeatherKind.Clear, controller.CurrentWeather);
            Assert.AreEqual(0f, controller.RainIntensity, 1e-4f);
            Assert.IsFalse(controller.IsAetherStorm);
            Assert.AreEqual(0f, Shader.GetGlobalFloat(WeatherController.RainIntensityShaderId), 1e-4f);
        }

        [Test]
        public void SetWeather_InvokesOnWeatherChangedOnlyWhenWeatherActuallyChanges()
        {
            var observed = new List<WeatherKind>();
            void Handler(WeatherKind kind) => observed.Add(kind);
            WeatherController.OnWeatherChanged += Handler;

            try
            {
                WeatherController controller = CreateController("Test_Weather_Events");

                // Setting Clear while already Clear must not fire duplicate event
                controller.SetWeather(WeatherKind.Clear);
                Assert.AreEqual(0, observed.Count);

                controller.SetWeather(WeatherKind.Rain);
                controller.SetWeather(WeatherKind.Rain); // duplicate -> ignored
                controller.SetWeather(WeatherKind.AetherStorm);
                controller.SetWeather(WeatherKind.CoastalFog);

                Assert.AreEqual(3, observed.Count);
                Assert.AreEqual(WeatherKind.Rain, observed[0]);
                Assert.AreEqual(WeatherKind.AetherStorm, observed[1]);
                Assert.AreEqual(WeatherKind.CoastalFog, observed[2]);
            }
            finally
            {
                WeatherController.OnWeatherChanged -= Handler;
            }
        }

        [Test]
        public void ResetGlobalShaderDefaults_ResetsRainIntensityShaderGlobalToZero()
        {
            WeatherController controller = CreateController("Test_Weather_ResetGlobal");
            controller.SetWeather(WeatherKind.AetherStorm);
            Assert.AreEqual(1.0f, Shader.GetGlobalFloat(WeatherController.RainIntensityShaderId), 1e-4f);

            WeatherController.ResetGlobalShaderDefaults();
            Assert.AreEqual(0f, Shader.GetGlobalFloat(WeatherController.RainIntensityShaderId), 1e-4f);
        }

        [Test]
        public void SetWeather_SanitizesOutOfRangeEnumValueToClear()
        {
            WeatherController controller = CreateController("Test_Weather_Sanitize");
            controller.SetWeather(WeatherKind.Rain);
            Assert.AreEqual(WeatherKind.Rain, controller.CurrentWeather);

            controller.SetWeather((WeatherKind)99);
            Assert.AreEqual(WeatherKind.Clear, controller.CurrentWeather);
            Assert.AreEqual(0f, controller.RainIntensity, 1e-4f);
            Assert.IsFalse(controller.IsAetherStorm);
        }

        [Test]
        public void EnsureInstance_CreatesAndReusesSingletonController()
        {
            WeatherController first = WeatherController.EnsureInstance();
            Assert.IsNotNull(first);
            _createdObjects.Add(first.gameObject);

            WeatherController second = WeatherController.EnsureInstance();
            Assert.AreSame(first, second);
            Assert.AreSame(first, WeatherController.Instance);
        }
    }
}
