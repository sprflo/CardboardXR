using System;
using System.Globalization;

namespace CardboardXR.Demos.Screen
{
    // The parts of PC Screen that can be checked without a phone or a PC: the PC address the user
    // types, and the frame-size limit that keeps a bad network packet from allocating too much.
    public static class ScreenRules
    {
        public const int k_DefaultPort = 9090;
        // A 1600x900 JPEG is a few hundred KB; this leaves plenty of room for a busy desktop while
        // still rejecting a corrupt length field.
        public const int k_MaxFrameBytes = 16 * 1024 * 1024;
        public const string k_HostPrefsKey = "CardboardXR.ScreenHost";

        // Accepts "192.168.1.23", "my-pc", or either with ":port". The address comes from a phone
        // alert, so trim whitespace and reject schemes/paths/IPv6 rather than guessing.
        public static bool TryParseHostPort(string input, out string host, out int port)
        {
            host = "";
            port = k_DefaultPort;
            if (string.IsNullOrEmpty(input))
                return false;
            input = input.Trim();
            if (input.Length == 0 || input.IndexOf('/') >= 0 || input.IndexOf('\\') >= 0)
                return false;
            for (var i = 0; i < input.Length; i++)
                if (char.IsWhiteSpace(input[i]))
                    return false;

            var colon = input.IndexOf(':');
            string hostPart;
            if (colon < 0)
            {
                hostPart = input;
            }
            else
            {
                if (input.IndexOf(':', colon + 1) >= 0)
                    return false;
                hostPart = input.Substring(0, colon);
                var portPart = input.Substring(colon + 1);
                if (!int.TryParse(portPart, NumberStyles.None, CultureInfo.InvariantCulture, out port))
                    return false;
                if (port < 1 || port > 65535)
                    return false;
            }

            if (hostPart.Length == 0 || hostPart.Length > 253)
                return false;
            for (var i = 0; i < hostPart.Length; i++)
            {
                var c = hostPart[i];
                if (!(char.IsLetterOrDigit(c) || c == '.' || c == '-' || c == '_'))
                    return false;
            }

            host = hostPart;
            return true;
        }

        public static string FormatHostPort(string host, int port) =>
            port == k_DefaultPort ? host : $"{host}:{port}";

        public static bool IsValidFrameLength(int length) => length > 0 && length <= k_MaxFrameBytes;
    }
}
