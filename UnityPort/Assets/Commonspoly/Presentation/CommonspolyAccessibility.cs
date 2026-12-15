using UnityEngine;

namespace Commonspoly.Presentation
{
    /// <summary>Shared persistent accessibility preferences for all Commonspoly UI screens.</summary>
    public static class CommonspolyAccessibility
    {
        private const string TextScalePreferenceKey = "commonspoly.accessibility.textScale";
        private const string HighContrastPreferenceKey = "commonspoly.accessibility.highContrast";

        public static float TextScale
        {
            get { return Mathf.Clamp(PlayerPrefs.GetFloat(TextScalePreferenceKey, 1f), 0.85f, 1.5f); }
        }

        public static bool HighContrast
        {
            get { return PlayerPrefs.GetInt(HighContrastPreferenceKey, 0) == 1; }
        }

        public static void AdjustTextScale(float delta)
        {
            PlayerPrefs.SetFloat(TextScalePreferenceKey, Mathf.Clamp(TextScale + delta, 0.85f, 1.5f));
            PlayerPrefs.Save();
        }

        public static void ToggleHighContrast()
        {
            PlayerPrefs.SetInt(HighContrastPreferenceKey, HighContrast ? 0 : 1);
            PlayerPrefs.Save();
        }
    }
}
