using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Commonspoly.Presentation
{
    /// <summary>
    /// Extensible localization registry. Locale identifiers use BCP-47-style tags
    /// (for example es-AR, pt-BR, zh-Hans, sr-Latn or ar).
    /// Missing entries fall back through the parent locale and then the configured
    /// default locale. Translation packs can be registered by the game or DLC.
    /// </summary>
    public static class CommonspolyLocalization
    {
        private const string PreferenceKey = "commonspoly.locale";
        private const string DefaultLocale = "es";
        private static readonly Dictionary<string, Dictionary<string, string>> Catalogs =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        private static string _locale;
        private static bool _initialized;

        public static event Action LocaleChanged;

        public static string CurrentLocale
        {
            get { EnsureInitialized(); return _locale; }
        }

        public static bool IsRightToLeft
        {
            get
            {
                EnsureInitialized();
                var language = _locale.Split('-')[0].ToLowerInvariant();
                return language == "ar" || language == "he" || language == "fa" ||
                       language == "ur" || language == "ps" || language == "sd" ||
                       language == "ug" || language == "yi";
            }
        }

        public static void RegisterCatalog(string locale, IDictionary<string, string> entries)
        {
            if (string.IsNullOrWhiteSpace(locale))
                throw new ArgumentException("Locale code cannot be empty.", nameof(locale));
            if (entries == null)
                throw new ArgumentNullException(nameof(entries));

            var normalized = NormalizeLocale(locale);
            Dictionary<string, string> catalog;
            if (!Catalogs.TryGetValue(normalized, out catalog))
            {
                catalog = new Dictionary<string, string>(StringComparer.Ordinal);
                Catalogs.Add(normalized, catalog);
            }

            foreach (var entry in entries)
            {
                if (string.IsNullOrWhiteSpace(entry.Key) || entry.Value == null)
                    continue;
                catalog[entry.Key] = entry.Value;
            }
        }

        public static void SetLocale(string locale, bool persist = true)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(locale))
                locale = DefaultLocale;

            var normalized = NormalizeLocale(locale);
            if (string.Equals(_locale, normalized, StringComparison.OrdinalIgnoreCase))
                return;

            _locale = normalized;
            if (persist)
                PlayerPrefs.SetString(PreferenceKey, _locale);
            LocaleChanged?.Invoke();
        }

        public static string Get(string key, string fallback = null)
        {
            EnsureInitialized();
            if (string.IsNullOrEmpty(key))
                return fallback ?? string.Empty;

            string value;
            var candidate = _locale;
            while (!string.IsNullOrEmpty(candidate))
            {
                Dictionary<string, string> catalog;
                if (Catalogs.TryGetValue(candidate, out catalog) &&
                    catalog.TryGetValue(key, out value))
                    return value;

                var separator = candidate.LastIndexOf('-');
                candidate = separator > 0 ? candidate.Substring(0, separator) : null;
            }

            Dictionary<string, string> defaultCatalog;
            if (Catalogs.TryGetValue(DefaultLocale, out defaultCatalog) &&
                defaultCatalog.TryGetValue(key, out value))
                return value;

            return fallback ?? key;
        }

        public static string Format(string key, string fallback, params object[] arguments)
        {
            return string.Format(CultureInfoForCurrentLocale(), Get(key, fallback), arguments);
        }

        public static CultureInfo CultureInfoForCurrentLocale()
        {
            EnsureInitialized();
            try { return CultureInfo.GetCultureInfo(_locale); }
            catch (CultureNotFoundException) { return CultureInfo.InvariantCulture; }
        }

        private static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;
            RegisterBuiltInCatalogs();

            var saved = PlayerPrefs.GetString(PreferenceKey, string.Empty);
            _locale = string.IsNullOrWhiteSpace(saved)
                ? DetectSystemLocale()
                : NormalizeLocale(saved);
        }

        private static string NormalizeLocale(string locale)
        {
            var cleaned = locale.Trim().Replace('_', '-');
            try { return CultureInfo.GetCultureInfo(cleaned).Name; }
            catch (CultureNotFoundException) { return cleaned; }
        }

        private static string DetectSystemLocale()
        {
            switch (Application.systemLanguage)
            {
                case SystemLanguage.Spanish: return "es";
                case SystemLanguage.English: return "en";
                case SystemLanguage.Portuguese: return "pt";
                case SystemLanguage.French: return "fr";
                case SystemLanguage.German: return "de";
                case SystemLanguage.Italian: return "it";
                case SystemLanguage.Dutch: return "nl";
                case SystemLanguage.Russian: return "ru";
                case SystemLanguage.Japanese: return "ja";
                case SystemLanguage.Korean: return "ko";
                case SystemLanguage.Chinese: return "zh-Hans";
                case SystemLanguage.Arabic: return "ar";
                case SystemLanguage.Hebrew: return "he";
                case SystemLanguage.Polish: return "pl";
                case SystemLanguage.Turkish: return "tr";
                case SystemLanguage.Ukrainian: return "uk";
                case SystemLanguage.Swedish: return "sv";
                case SystemLanguage.Norwegian: return "nb";
                case SystemLanguage.Danish: return "da";
                case SystemLanguage.Finnish: return "fi";
                case SystemLanguage.Czech: return "cs";
                case SystemLanguage.Hungarian: return "hu";
                case SystemLanguage.Greek: return "el";
                case SystemLanguage.Thai: return "th";
                case SystemLanguage.Vietnamese: return "vi";
                case SystemLanguage.Indonesian: return "id";
                case SystemLanguage.Malay: return "ms";
                case SystemLanguage.Hindi: return "hi";
                case SystemLanguage.Bengali: return "bn";
                case SystemLanguage.Persian: return "fa";
                case SystemLanguage.Urdu: return "ur";
                case SystemLanguage.SerboCroatian: return "sr";
                case SystemLanguage.Romanian: return "ro";
                case SystemLanguage.Bulgarian: return "bg";
                case SystemLanguage.Slovak: return "sk";
                case SystemLanguage.Slovenian: return "sl";
                case SystemLanguage.Catalan: return "ca";
                case SystemLanguage.Basque: return "eu";
                case SystemLanguage.Galician: return "gl";
                case SystemLanguage.Icelandic: return "is";
                case SystemLanguage.Lithuanian: return "lt";
                case SystemLanguage.Latvian: return "lv";
                case SystemLanguage.Estonian: return "et";
                case SystemLanguage.Afrikaans: return "af";
                case SystemLanguage.Swahili: return "sw";
                case SystemLanguage.Filipino: return "fil";
                default: return DefaultLocale;
            }
        }

        private static void RegisterBuiltInCatalogs()
        {
            RegisterCatalog("es", new Dictionary<string, string>
            {
                { "ui.language", "Idioma" },
                { "ui.language.auto", "Automático" },
                { "ui.settings", "Configuración" },
                { "ui.accessibility", "Accesibilidad" },
                { "ui.text_size", "Tamaño del texto" },
                { "ui.high_contrast", "Alto contraste" },
                { "ui.back", "Volver" },
                { "ui.close", "Cerrar" },
                { "ui.previous", "Anterior" },
                { "ui.next", "Siguiente" },
                { "ui.help", "Ayuda" },
                { "ui.history", "Historial" }
            });
            RegisterCatalog("en", new Dictionary<string, string>
            {
                { "ui.language", "Language" },
                { "ui.language.auto", "Automatic" },
                { "ui.settings", "Settings" },
                { "ui.accessibility", "Accessibility" },
                { "ui.text_size", "Text size" },
                { "ui.high_contrast", "High contrast" },
                { "ui.back", "Back" },
                { "ui.close", "Close" },
                { "ui.previous", "Previous" },
                { "ui.next", "Next" },
                { "ui.help", "Help" },
                { "ui.history", "History" }
            });
        }
    }
}
