using System;

namespace Commonspoly.Presentation
{
    /// <summary>Maps internal network diagnostics to safe, localized player messages.</summary>
    public static class CommonspolyNetworkErrorText
    {
        public static string ToPlayerMessage(string diagnostic)
        {
            string code = diagnostic ?? string.Empty;
            int separator = code.IndexOf(':');
            if (separator >= 0) code = code.Substring(0, separator);
            code = code.Trim().ToUpperInvariant();
            string key = "lobby.error.unknown";
            if (code.Contains("AUTH") || code.Contains("UID") || code.Contains("IDENTITY") || code.Contains("EMAIL") || code.Contains("VERIFIED")) key = "lobby.error.auth";
            else if (code.Contains("CONNECT") || code.Contains("TRANSPORT") || code.Contains("PRESENCE") || code.Contains("HEARTBEAT") || code.Contains("NETWORK") || code.Contains("SNAPSHOT")) key = "lobby.error.connection";
            else if (code.Contains("FULL")) key = "lobby.error.full";
            else if (code.Contains("CHARACTER") || code.Contains("SELECTION")) key = "lobby.error.selection";
            else if (code.Contains("HOST_ONLY") || code.Contains("UNAUTHORIZED") || code.Contains("NOT_ROOM_MEMBER") || code.Contains("NOT_AUTHENTICATED") || code.Contains("PERMISSION")) key = "lobby.error.permission";
            else if (code.Contains("INVALID") || code.Contains("MISMATCH") || code.Contains("MISSING") || code.Contains("REQUIRED")) key = "lobby.error.input";
            else if (code.Contains("ROOM") || code.Contains("MEMBER") || code.Contains("ROUND") || code.Contains("ACTION") || code.Contains("VERSION") || code.Contains("STALE")) key = "lobby.error.room";
            return CommonspolyLocalization.Get(key, "No se pudo completar la operación. Revisá tu conexión e intentá nuevamente.");
        }
    }
}
