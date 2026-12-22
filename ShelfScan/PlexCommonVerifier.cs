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

using System.Text.RegularExpressions;

namespace ShelfScan
{
    /// <summary>
    /// Plex verification methods that are common to movies and TV shows, and the small
    /// string helpers that both checks share.
    /// </summary>
    internal sealed partial class PlexCommonVerifier
    {
        /// <summary>
        /// Words that start a split part, written as a regex.
        /// </summary>
        private const string SplitPartWords = "cd|disc|disk|dvd|part|pt";

        /// <summary>Folder names that hold extras. Plex lists these for TV; movies use the same list.</summary>
        private static readonly string[] ExtraFolderNames =
        [
            "Behind The Scenes", "Deleted Scenes", "Featurettes", "Interviews",
            "Scenes", "Shorts", "Trailers", "Other"
        ];

        /// <summary>Plex supports at most this many parts in one split file.</summary>
        private const int MaxSplitParts = 8;

        /// <summary>
        /// Record a problem found with a file.
        /// </summary>
        /// <param name="filePath">Full path of the file.</param>
        /// <param name="message">What is wrong with it.</param>
        /// <returns>Always false, so a check can return it directly.</returns>
        public static bool RecordProblem(string filePath, string message)
        {
            Globals.AddProblem(filePath, message);
            return false;
        }

        /// <summary>
        /// Check that every ID block in a name is well formed: an IMDb ID is 'tt' and digits, a TMDB
        /// or TVDB ID is digits. Other blocks, such as editions, are not looked at.
        /// </summary>
        /// <param name="filePath">Full path of the file, used to record any problem.</param>
        /// <param name="name">The file or folder name to check.</param>
        /// <param name="nameLabel">What the name is, for the message, such as "folder".</param>
        /// <returns>True if every ID block is well formed.</returns>
        public static bool CheckIdBlocks(string filePath, string name, string nameLabel)
        {
            bool allGood = true;

            foreach (string block in GetBraceBlocks(name))
            {
                if (!TryGetBlockParts(block, out string kind, out string value))
                    continue;

                string? problem = GetIdProblem(block, kind, value);
                if (problem == null)
                    continue;

                RecordProblem(filePath, $"{problem} (in {nameLabel})");
                allGood = false;
            }

            return allGood;
        }

        /// <summary>
        /// Check that no ID or edition is written in square brackets, as in '[tmdb-123]'. Plex only
        /// reads these in curly braces, so it would ignore them. Other text in square brackets,
        /// such as '[1080p]', is ignored by Plex and not checked.
        /// </summary>
        /// <param name="filePath">Full path of the file, used to record any problem.</param>
        /// <param name="name">The file or folder name to check.</param>
        /// <param name="nameLabel">What the name is, for the message, such as "folder".</param>
        /// <returns>True if no ID or edition is in square brackets.</returns>
        public static bool CheckNoSquareBracketIds(string filePath, string name, string nameLabel)
        {
            bool allGood = true;

            foreach (Match match in SquareBracketIdRegex().Matches(name))
            {
                string curlyForm = $"{{{match.Value[1..^1]}}}";

                RecordProblem(filePath, $"'{match.Value}' is in square brackets, so Plex ignores it. Use {curlyForm} (in {nameLabel}).");
                allGood = false;
            }

            return allGood;
        }

        /// <summary>
        /// Matches an ID or edition in square brackets, such as "[tmdb-123]" or "[edition-Extended]",
        /// ignoring case.
        /// </summary>
        /// <returns>The regex.</returns>
        [GeneratedRegex(@"\[(?:imdb|tmdb|tvdb|edition)-[^\]]*\]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex SquareBracketIdRegex();

        /// <summary>
        /// Say what is wrong with an ID block, if anything.
        /// </summary>
        /// <param name="block">The block with its braces, such as "{imdb-tt123}".</param>
        /// <param name="kind">The kind of block, in lower case: imdb, tmdb, tvdb or edition.</param>
        /// <param name="value">The text after the kind and its dash, such as "tt123".</param>
        /// <returns>A message, or null if the block is not an ID block or is well formed.</returns>
        private static string? GetIdProblem(string block, string kind, string value)
        {
            bool isImdbNumber = value.StartsWith("tt", StringComparison.OrdinalIgnoreCase) && IsAllDigits(value[2..]);

            if (kind == "imdb" && !isImdbNumber)
                return $"IMDb ID '{block}' is not valid. It must be 'tt' and digits, as in {{imdb-tt1234567}}.";

            if ((kind == "tmdb" || kind == "tvdb") && !IsAllDigits(value))
                return $"ID '{block}' is not valid. The ID must be a number, as in {{tmdb-123}}.";

            return null;
        }

        /// <summary>
        /// Split a { } block into its kind and value, such as "imdb" and "tt123" for "{imdb-tt123}".
        /// Only the four kinds ShelfScan knows are recognised: imdb, tmdb, tvdb and edition. Case is
        /// ignored.
        /// </summary>
        /// <param name="block">The block with its braces, such as "{tmdb-123}".</param>
        /// <param name="kind">The kind of block in lower case, if recognised.</param>
        /// <param name="value">The text after the kind and its dash, if recognised. It can be empty.</param>
        /// <returns>True if the block is one of the four kinds.</returns>
        public static bool TryGetBlockParts(string block, out string kind, out string value)
        {
            kind = string.Empty;
            value = string.Empty;

            Match match = KnownBlockRegex().Match(block);
            if (!match.Success)
                return false;

            kind = match.Groups["kind"].Value.ToLowerInvariant();
            value = match.Groups["value"].Value;
            return true;
        }

        /// <summary>
        /// Matches a whole { } block of a known kind, such as "{imdb-tt123}" or "{edition-Extended}",
        /// ignoring case. The group "kind" is the kind and the group "value" is the text after the dash.
        /// </summary>
        /// <returns>The regex.</returns>
        [GeneratedRegex(@"^\{(?<kind>imdb|tmdb|tvdb|edition)-(?<value>[^}]*)\}$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex KnownBlockRegex();

        /// <summary>
        /// Check that a file that is one part of a split file is not one of too many parts, and
        /// that every part has the same file extension. The other files in the same folder are
        /// looked at. A file that is not a split part passes.
        /// </summary>
        /// <param name="filePath">Full path of the file to check.</param>
        /// <returns>True if the file is not a split part, or its set of parts is valid.</returns>
        public static bool CheckSplitParts(string filePath)
        {
            string? folderPath = Path.GetDirectoryName(filePath);

            if (folderPath == null || !TryGetSplitSetName(Path.GetFileNameWithoutExtension(filePath), out string setName))
                return true;

            int partCount = 0;
            List<string> extensions = [];

            foreach (string sibling in Directory.GetFiles(folderPath))
            {
                bool isMediaFile = Globals.MediaExtensions.Contains(Path.GetExtension(sibling), StringComparer.OrdinalIgnoreCase);

                if (!isMediaFile || !TryGetSplitSetName(Path.GetFileNameWithoutExtension(sibling), out string siblingSetName))
                    continue;

                if (!siblingSetName.Equals(setName, StringComparison.OrdinalIgnoreCase))
                    continue;

                partCount++;

                string extension = Path.GetExtension(sibling).ToLowerInvariant();
                if (!extensions.Contains(extension))
                    extensions.Add(extension);
            }

            bool allGood = true;

            if (partCount > MaxSplitParts)
            {
                RecordProblem(filePath, $"Too many parts. '{setName}' has {partCount} parts and Plex supports at most {MaxSplitParts}.");
                allGood = false;
            }

            if (extensions.Count > 1)
            {
                RecordProblem(filePath, $"The parts of '{setName}' use different file formats ({string.Join(", ", extensions)}). They must all be the same format.");
                allGood = false;
            }

            return allGood;
        }

        /// <summary>
        /// Find the name that all the parts of a split file share, such as 'Show - S01E15' for
        /// 'Show - S01E15 - pt3'.
        /// </summary>
        /// <param name="name">File name without its extension.</param>
        /// <param name="setName">The name before the split part, if the name ends with one.</param>
        /// <returns>True if the name ends with ' - ' and a split part such as pt3.</returns>
        public static bool TryGetSplitSetName(string name, out string setName)
        {
            setName = string.Empty;

            Match match = TrailingSplitPartRegex().Match(name);
            if (!match.Success || match.Groups["number"].Length == 0)
                return false;

            setName = name[..match.Index].Trim();
            return true;
        }

        /// <summary>
        /// Matches a split word and its number at the end of a name, with a dash before it, such
        /// as " - pt3" in "Show - S01E15 - pt3", ignoring case. The group "word" is the split word
        /// and the group "number" is the digits after it, which are empty when the number is missing.
        /// </summary>
        /// <returns>The regex.</returns>
        [GeneratedRegex($" - (?<word>{SplitPartWords})(?<number>[0-9]*)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex TrailingSplitPartRegex();

        /// <summary>
        /// Check if a folder name is one of the extras folders, such as Trailers. Case is ignored.
        /// </summary>
        /// <param name="folderName">Name of the folder.</param>
        /// <returns>True if it is an extras folder.</returns>
        public static bool IsExtrasFolderName(string folderName)
        {
            return Array.Exists(ExtraFolderNames, name => name.Equals(folderName, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Check if a file name ends with an extra suffix such as -trailer. A number can follow the
        /// suffix, as in -deleted2. Case is ignored.
        /// </summary>
        /// <param name="filePath">Full path of the file. Only its name, without the extension, is looked at.</param>
        /// <returns>True if the file is an inline extra.</returns>
        public static bool HasExtraSuffix(string filePath)
        {
            return ExtraSuffixRegex().IsMatch(Path.GetFileNameWithoutExtension(filePath));
        }

        /// <summary>
        /// Matches an extra suffix at the end of a name, such as "-trailer" or "-deleted2", ignoring
        /// case. Plex lists these for TV; movies use the same list.
        /// </summary>
        /// <returns>The regex.</returns>
        [GeneratedRegex("-(behindthescenes|deleted|featurette|interview|scene|short|trailer|other)[0-9]*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex ExtraSuffixRegex();

        /// <summary>
        /// Find a split word with no number at the end of a name, such as 'pt' in 'Show - S01E15 - pt'.
        /// </summary>
        /// <param name="name">File name without its extension.</param>
        /// <param name="splitWord">The split word as written in the name, if the name ends with one.</param>
        /// <returns>True if the name ends with ' - ' and a split word that has no number after it.</returns>
        public static bool TryGetTrailingSplitWord(string name, out string splitWord)
        {
            splitWord = string.Empty;

            Match match = TrailingSplitPartRegex().Match(name);
            if (!match.Success || match.Groups["number"].Length > 0)
                return false;

            splitWord = match.Groups["word"].Value;
            return true;
        }

        /// <summary>
        /// Check that text is one or more digits, 0 to 9 only.
        /// </summary>
        /// <param name="text">The text to check.</param>
        /// <returns>True if the text is not empty and holds only digits.</returns>
        public static bool IsAllDigits(string text)
        {
            if (text.Length == 0)
                return false;

            foreach (char letter in text)
            {
                if (!char.IsAsciiDigit(letter))
                    return false;
            }

            return true;
        }

        /// <summary>
        /// Find each { } block in a name. The braces are part of the block.
        /// </summary>
        /// <param name="name">The name to search.</param>
        /// <returns>The blocks in the order they appear, such as "{tmdb-123}".</returns>
        public static List<string> GetBraceBlocks(string name)
        {
            List<string> blocks = [];

            foreach (Match match in BraceBlockRegex().Matches(name))
                blocks.Add(match.Value);

            return blocks;
        }

        /// <summary>
        /// Remove each { } block from a name.
        /// </summary>
        /// <param name="name">The name to clean.</param>
        /// <returns>The name without those blocks. Spaces around them are left in place.</returns>
        public static string RemoveBraceBlocks(string name)
        {
            return BraceBlockRegex().Replace(name, string.Empty);
        }

        /// <summary>
        /// Remove each [ ] block from a name.
        /// </summary>
        /// <param name="name">The name to clean.</param>
        /// <returns>The name without those blocks. Spaces around them are left in place.</returns>
        public static string RemoveSquareBlocks(string name)
        {
            return SquareBlockRegex().Replace(name, string.Empty);
        }

        /// <summary>
        /// Remove each {edition-...} block from a name. Case is ignored.
        /// </summary>
        /// <param name="name">The name to clean.</param>
        /// <returns>The name without those blocks. Spaces around them are left in place.</returns>
        public static string RemoveEditionBlocks(string name)
        {
            return EditionBlockRegex().Replace(name, string.Empty);
        }

        /// <summary>
        /// Matches a { } block, such as "{tmdb-123}": a brace, anything except a closing brace, then a closing brace.
        /// </summary>
        /// <returns>The regex.</returns>
        [GeneratedRegex(@"\{[^}]*\}")]
        private static partial Regex BraceBlockRegex();

        /// <summary>
        /// Matches a [ ] block, such as "[1080p]": a bracket, anything except a closing bracket, then a closing bracket.
        /// </summary>
        /// <returns>The regex.</returns>
        [GeneratedRegex(@"\[[^\]]*\]")]
        private static partial Regex SquareBlockRegex();

        /// <summary>
        /// Matches an edition block, such as "{edition-Director's Cut}", ignoring case.
        /// </summary>
        /// <returns>The regex.</returns>
        [GeneratedRegex(@"\{edition-[^}]*\}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex EditionBlockRegex();
    }
}
