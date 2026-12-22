/*
 * ShelfScan - Scans a media library for Plex naming compliance.
 * http://github.com/mrsilver76/shelfscan/
 *
 * Copyright (C) 2025 Richard Lawrence
 *
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation, either version 2 of the License, or
 * (at your option) any later version.
 *
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU General Public License for more details.
 *
 * You should have received a copy of the GNU General Public License
 * along with this program.  If not, see <https://www.gnu.org/licenses/>.
*/

namespace ShelfScan
{
    /// <summary>
    /// Writes out the problems that the verifiers recorded in Globals.Problems.
    /// </summary>
    internal sealed class ReportGenerator
    {
        /// <summary>Width of the " * " bullet, which the lines of a wrapped message line up under.</summary>
        private const int BulletIndent = 3;

        /// <summary>ANSI escape that switches the text colour to #b3bbfa.</summary>
        private const string FileNameColour = "\u001b[38;2;179;187;250m";

        /// <summary>ANSI escape that returns the text to the default colour.</summary>
        private const string ColourReset = "\u001b[0m";

        /// <summary>
        /// Write the scan results: invalid files first, each once with all its problems,
        /// then (with -p) the valid files. Both lists are sorted by path and a list with
        /// no entries is left out.
        /// </summary>
        /// <param name="files">Every file that was checked.</param>
        public static void WriteTextReport(List<string> files)
        {
            int wrapWidth = GetWrapWidth();
            var invalid = files.Where(Globals.Problems.ContainsKey).ToList();
            invalid.Sort(StringComparer.OrdinalIgnoreCase);

            if (invalid.Count > 0)
            {
                Console.WriteLine($"Invalid files ({invalid.Count:N0}):");
                foreach (var file in invalid)
                {
                    Console.WriteLine();
                    WriteFileName(file);

                    foreach (var message in Globals.Problems[file])
                    {
                        var lines = WrapText(message, BulletIndent, wrapWidth);
                        Console.WriteLine($" * {lines[0]}");

                        foreach (var line in lines.Skip(1))
                            Console.WriteLine($"{new string(' ', BulletIndent)}{line}");
                    }
                }

                Console.WriteLine();
            }

            if (!Globals.ShowPasses)
                return;

            var valid = files.Where(f => !Globals.Problems.ContainsKey(f)).ToList();
            valid.Sort(StringComparer.OrdinalIgnoreCase);

            if (valid.Count > 0)
            {
                Console.WriteLine($"Valid files ({valid.Count:N0}):");
                Console.WriteLine();

                foreach (var file in valid)
                    WriteFileName(file);

                Console.WriteLine();
            }
        }

        /// <summary>
        /// Writes a file path on its own line. On a console it is blue. Output sent to a
        /// file or a pipe, or a console that would not take UTF-8, gets plain text with no escape codes.
        /// </summary>
        /// <param name="path">The full path of the file.</param>
        private static void WriteFileName(string path)
        {
            if (Console.IsOutputRedirected || !Globals.UseColour)
                Console.WriteLine(path);
            else
                Console.WriteLine($"{FileNameColour}{path}{ColourReset}");
        }

        /// <summary>
        /// Works out how wide the report lines may be. Output sent to a file or a pipe is
        /// never wrapped.
        /// </summary>
        /// <returns>The width in characters, or 0 if lines should not be wrapped.</returns>
        public static int GetWrapWidth()
        {
            if (Console.IsOutputRedirected)
                return 0;

            try
            {
                // Stop one column short so a full line doesn't push the cursor onto the next line early.
                return Console.WindowWidth - 1;
            }
            catch
            {
                // No console to measure, so leave the lines as they are.
                return 0;
            }
        }

        /// <summary>
        /// Splits text into lines at word boundaries. A word longer than a line is kept whole.
        /// </summary>
        /// <param name="text">The text to wrap.</param>
        /// <param name="indent">Characters the caller puts in front of every line.</param>
        /// <param name="width">Full line width including the indent, or 0 for no wrapping.</param>
        /// <returns>The lines of text, at least one, without the indent.</returns>
        public static List<string> WrapText(string text, int indent, int width)
        {
            int lineLength = width - indent;

            if (width <= 0 || lineLength < 1)
                return [text];

            if (text.Length <= lineLength)
                return [text];

            List<string> lines = [];
            string current = "";

            foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (current.Length == 0)
                    current = word;
                else if (current.Length + 1 + word.Length <= lineLength)
                    current = $"{current} {word}";
                else
                {
                    lines.Add(current);
                    current = word;
                }
            }

            lines.Add(current);
            return lines;
        }
    }
}
