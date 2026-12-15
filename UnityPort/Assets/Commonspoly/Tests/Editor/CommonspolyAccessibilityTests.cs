#if UNITY_EDITOR
using Commonspoly.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace Commonspoly.Tests
{
    public sealed class CommonspolyAccessibilityTests
    {
        private const string TextScaleKey = "commonspoly.accessibility.textScale";
        private const string HighContrastKey = "commonspoly.accessibility.highContrast";
        private bool _hadScale;
        private float _previousScale;
        private bool _hadContrast;
        private int _previousContrast;

        [SetUp]
        public void SetUp()
        {
            _hadScale = PlayerPrefs.HasKey(TextScaleKey);
            _previousScale = PlayerPrefs.GetFloat(TextScaleKey, 1f);
            _hadContrast = PlayerPrefs.HasKey(HighContrastKey);
            _previousContrast = PlayerPrefs.GetInt(HighContrastKey, 0);
            PlayerPrefs.DeleteKey(TextScaleKey);
            PlayerPrefs.DeleteKey(HighContrastKey);
        }

        [TearDown]
        public void TearDown()
        {
            if (_hadScale) PlayerPrefs.SetFloat(TextScaleKey, _previousScale);
            else PlayerPrefs.DeleteKey(TextScaleKey);
            if (_hadContrast) PlayerPrefs.SetInt(HighContrastKey, _previousContrast);
            else PlayerPrefs.DeleteKey(HighContrastKey);
            PlayerPrefs.Save();
        }

        [Test]
        public void TextScale_AdjustsInTenths()
        {
            CommonspolyAccessibility.AdjustTextScale(-0.1f);
            Assert.AreEqual(0.9f, CommonspolyAccessibility.TextScale, 0.001f);
            CommonspolyAccessibility.AdjustTextScale(0.2f);
            Assert.AreEqual(1.1f, CommonspolyAccessibility.TextScale, 0.001f);
        }

        [Test]
        public void TextScale_IsClampedToSupportedRange()
        {
            CommonspolyAccessibility.AdjustTextScale(-10f);
            Assert.AreEqual(0.85f, CommonspolyAccessibility.TextScale, 0.001f);
            CommonspolyAccessibility.AdjustTextScale(10f);
            Assert.AreEqual(1.5f, CommonspolyAccessibility.TextScale, 0.001f);
        }

        [Test]
        public void HighContrast_TogglePersistsAndAlternates()
        {
            Assert.IsFalse(CommonspolyAccessibility.HighContrast);
            CommonspolyAccessibility.ToggleHighContrast();
            Assert.IsTrue(CommonspolyAccessibility.HighContrast);
            CommonspolyAccessibility.ToggleHighContrast();
            Assert.IsFalse(CommonspolyAccessibility.HighContrast);
        }
    }
}
#endif
