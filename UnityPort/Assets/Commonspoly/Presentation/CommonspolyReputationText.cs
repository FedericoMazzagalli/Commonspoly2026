using System;
using System.Globalization;
using Commonspoly.Core.Domain;

namespace Commonspoly.Presentation
{
    /// <summary>Resolves reputation-history reasons at display time, not when the event is recorded.</summary>
    public static class CommonspolyReputationText
    {
        public static string LocalizeReason(ReputationEvent entry)
        {
            if (entry == null) return string.Empty;
            if (string.IsNullOrWhiteSpace(entry.ReasonKey))
                return entry.Reason ?? string.Empty;

            var template = CommonspolyLocalization.Get(entry.ReasonKey, entry.Reason ?? string.Empty);
            var source = entry.ReasonArguments ?? new string[0];
            var args = new object[source.Length];
            for (var i = 0; i < source.Length; i++)
                args[i] = source[i] ?? string.Empty;

            try
            {
                return string.Format(CommonspolyLocalization.CultureInfoForCurrentLocale(), template, args);
            }
            catch (FormatException)
            {
                return entry.Reason ?? string.Empty;
            }
        }
    }
}
