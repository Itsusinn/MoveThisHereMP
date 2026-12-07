using System;
using System.Collections.Generic;
using System.Text;

namespace MoveThisHere.Dev
{
    /// <summary>
    /// One parsed line from the dev harness command file, e.g.
    /// <c>hp cap 145751 "Marker #1" 1500</c>.
    ///
    /// Deliberately free of Unity and game types so the multiplayer test program
    /// can cover the parsing rules without a running game.
    /// </summary>
    internal readonly struct HarnessCommand
    {
        private const string Prefix = "hp";
        private const string AltPrefix = "mth";

        public readonly string Verb;
        public readonly string[] Arguments;

        public HarnessCommand(string verb, string[] arguments)
        {
            Verb = verb;
            Arguments = arguments;
        }

        /// <summary>
        /// Parses one line. Returns false for blank lines, comments and broken
        /// quoting; <paramref name="error"/> is set only for a real mistake so a
        /// comment is skipped silently.
        ///
        /// Rules: a leading "hp" or "mth" tag is optional and case-insensitive,
        /// double quotes group an argument that contains spaces, and '#' starts
        /// a comment only as the first non-space character (names may contain #).
        /// </summary>
        public static bool TryParse(string line, out HarnessCommand command, out string error)
        {
            command = default;
            error = null;
            if (line == null) return false;

            string text = line.Trim();
            if (text.Length == 0 || text[0] == '#') return false;

            var tokens = new List<string>();
            var current = new StringBuilder();
            bool quoted = false;
            bool started = false;

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (quoted)
                {
                    if (c == '"') quoted = false;
                    else current.Append(c);
                    continue;
                }

                if (c == '"')
                {
                    quoted = true;
                    started = true;
                    continue;
                }

                if (char.IsWhiteSpace(c))
                {
                    if (started)
                    {
                        tokens.Add(current.ToString());
                        current.Clear();
                        started = false;
                    }
                    continue;
                }

                current.Append(c);
                started = true;
            }

            if (quoted)
            {
                error = "unterminated quote";
                return false;
            }

            if (started) tokens.Add(current.ToString());
            if (tokens.Count == 0) return false;

            int first = IsPrefix(tokens[0]) ? 1 : 0;
            if (first >= tokens.Count)
            {
                error = "missing command";
                return false;
            }

            string verb = tokens[first].ToLowerInvariant();
            var arguments = new string[tokens.Count - first - 1];
            tokens.CopyTo(first + 1, arguments, 0, arguments.Length);
            command = new HarnessCommand(verb, arguments);
            return true;
        }

        private static bool IsPrefix(string token) =>
            token.Equals(Prefix, StringComparison.OrdinalIgnoreCase) ||
            token.Equals(AltPrefix, StringComparison.OrdinalIgnoreCase);
    }
}
