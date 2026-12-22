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
    /// Plex verification methods for movie files.
    /// </summary>
    internal sealed partial class PlexMovieVerifier
    {
        /// <summary>The most characters Plex allows in an edition name.</summary>
        private const int MaxEditionLength = 32;

        /// <summary>
        /// Verify a movie file against Plex naming rules. Every problem found is recorded.
        /// </summary>
        /// <param name="filePath">Full path of the movie file.</param>
        /// <param name="rootFolder">Folder being scanned. A file directly in it skips the folder checks.</param>
        /// <returns>True if all naming rules pass, otherwise false.</returns>
        public static bool VerifyMovies(string filePath, string rootFolder)
        {
            string fileName = Path.GetFileName(filePath);
            string fileNameNoExt = Path.GetFileNameWithoutExtension(fileName);
            string folderPath = Path.GetDirectoryName(filePath)!;
            string parentFolder = Path.GetFileName(folderPath);

            // Extras are not checked
            if (IsExtrasFolder(parentFolder))
                return true;

            if (PlexCommonVerifier.HasExtraSuffix(filePath))
                return true;

            bool allGood = true;
            bool inRoot = IsSameFolder(folderPath, rootFolder);

            // A file directly in the scanned folder has no movie folder to compare with
            if (!inRoot)
            {
                if (!CheckBlocksExistIn(filePath, fileNameNoExt, "filename", parentFolder, "folder"))
                    allGood = false;

                if (!CheckBlocksExistIn(filePath, parentFolder, "folder", fileNameNoExt, "filename"))
                    allGood = false;
            }

            // The core name checks do not depend on the folder, so they always run
            if (!VerifyCoreName(filePath, fileNameNoExt))
                allGood = false;

            if (!inRoot && !CheckFolderMatchesFileName(filePath, fileNameNoExt, parentFolder))
                allGood = false;

            string? movieFolder = null;

            if (!inRoot)
                movieFolder = parentFolder;

            if (!VerifyBlocks(filePath, fileName, movieFolder))
                allGood = false;

            if (!PlexCommonVerifier.CheckSplitParts(filePath))
                allGood = false;

            return allGood;
        }

        /// <summary>
        /// Check the { } blocks in the file name and, if there is one, the movie folder name.
        /// Every problem found is recorded.
        /// </summary>
        /// <param name="filePath">Full path of the file.</param>
        /// <param name="fileName">File name with its extension.</param>
        /// <param name="folderName">Name of the movie folder, or null if the file is in the scanned folder.</param>
        /// <returns>True if all blocks are valid.</returns>
        private static bool VerifyBlocks(string filePath, string fileName, string? folderName)
        {
            bool allGood = true;

            if (!CheckAllowedBlocks(filePath, fileName, "filename"))
                allGood = false;

            if (!PlexCommonVerifier.CheckIdBlocks(filePath, fileName, "filename"))
                allGood = false;

            if (!PlexCommonVerifier.CheckNoSquareBracketIds(filePath, fileName, "filename"))
                allGood = false;

            if (!CheckEditionLength(filePath, fileName, "filename"))
                allGood = false;

            if (folderName == null)
                return allGood;

            if (!CheckAllowedBlocks(filePath, folderName, "folder"))
                allGood = false;

            if (!PlexCommonVerifier.CheckIdBlocks(filePath, folderName, "folder"))
                allGood = false;

            if (!PlexCommonVerifier.CheckNoSquareBracketIds(filePath, folderName, "folder"))
                allGood = false;

            if (!CheckEditionLength(filePath, folderName, "folder"))
                allGood = false;

            return allGood;
        }

        /// <summary>
        /// Check that every edition name in a name is at most 32 characters, as in
        /// '{edition-Director's Cut}'.
        /// </summary>
        /// <param name="filePath">Full path of the file, used to record any problem.</param>
        /// <param name="name">The file or folder name to check.</param>
        /// <param name="nameLabel">What the name is, for the message: "filename" or "folder".</param>
        /// <returns>True if every edition name is short enough.</returns>
        private static bool CheckEditionLength(string filePath, string name, string nameLabel)
        {
            bool allGood = true;

            foreach (string block in PlexCommonVerifier.GetBraceBlocks(name))
            {
                if (!PlexCommonVerifier.TryGetBlockParts(block, out string kind, out string editionName) || kind != "edition")
                    continue;

                if (editionName.Length <= MaxEditionLength)
                    continue;

                PlexCommonVerifier.RecordProblem(filePath, $"Edition '{editionName}' in {nameLabel} is {editionName.Length} characters. Plex allows at most {MaxEditionLength}.");
                allGood = false;
            }

            return allGood;
        }

        /// <summary>
        /// Check that every { } block in a name is an IMDb ID, a TMDB ID or an edition.
        /// </summary>
        /// <param name="filePath">Full path of the file, used to record any problem.</param>
        /// <param name="name">The file or folder name to check.</param>
        /// <param name="nameLabel">What the name is, for the message: "filename" or "folder".</param>
        /// <returns>True if every block is one of those.</returns>
        private static bool CheckAllowedBlocks(string filePath, string name, string nameLabel)
        {
            bool allGood = true;

            foreach (string block in PlexCommonVerifier.GetBraceBlocks(name))
            {
                // A TVDB ID is a known block but only TV names use it
                if (PlexCommonVerifier.TryGetBlockParts(block, out string kind, out _) && kind != "tvdb")
                    continue;

                PlexCommonVerifier.RecordProblem(filePath, $"Block '{block}' in {nameLabel} is not allowed in a movie name. Use {{imdb-tt...}}, {{tmdb-...}} or {{edition-...}}.");
                allGood = false;
            }

            return allGood;
        }

        /// <summary>
        /// Verify the core of a movie name: title, year, optional split part and year range. { } and
        /// [ ] blocks are ignored. Every problem found is recorded.
        /// </summary>
        /// <param name="filePath">Full path of the file.</param>
        /// <param name="fileNameNoExt">File name without its extension.</param>
        /// <returns>True if the core name is valid.</returns>
        private static bool VerifyCoreName(string filePath, string fileNameNoExt)
        {
            string coreName = PlexCommonVerifier.RemoveBraceBlocks(fileNameNoExt);
            coreName = PlexCommonVerifier.RemoveSquareBlocks(coreName).Trim();

            int yearStart = FindYearStart(coreName);
            if (yearStart < 0)
            {
                // Everything below needs the title and year, so stop here
                return PlexCommonVerifier.RecordProblem(filePath, "Invalid naming format. Expected 'Movie Name (YYYY){optional split}'");
            }

            string title = coreName[..yearStart].Trim();
            string yearText = coreName.Substring(yearStart + 1, 4);
            string afterYear = coreName[(yearStart + 6)..].Trim();
            bool allGood = true;

            if (!CheckTitleBeforeYear(filePath, title))
                allGood = false;

            if (!CheckSpaceBeforeYear(filePath, coreName, yearStart))
                allGood = false;

            if (!CheckTextAfterYear(filePath, afterYear))
                allGood = false;

            if (!CheckYearRange(filePath, yearText))
                allGood = false;

            return allGood;
        }

        /// <summary>
        /// Find the year in brackets, such as (2019), after at least one character of title.
        /// </summary>
        /// <param name="name">The name to search.</param>
        /// <returns>The position of the opening bracket, or -1 if there is no year.</returns>
        private static int FindYearStart(string name)
        {
            Match match = YearAfterTitleRegex().Match(name);
            if (!match.Success)
                return -1;

            return match.Groups[1].Index;
        }

        /// <summary>
        /// Matches any one character and then a year in brackets, such as " (2019)" in
        /// "Movie (2019)". The first character makes sure there is a title before the year.
        /// Group 1 is the year with its brackets, "(2019)".
        /// </summary>
        /// <returns>The regex.</returns>
        [GeneratedRegex(@".(\([0-9]{4}\))")]
        private static partial Regex YearAfterTitleRegex();

        /// <summary>
        /// Check that there is a title before the year.
        /// </summary>
        /// <param name="filePath">Full path of the file.</param>
        /// <param name="title">The text before the year.</param>
        /// <returns>True if the title is not empty.</returns>
        private static bool CheckTitleBeforeYear(string filePath, string title)
        {
            if (title.Length > 0)
                return true;

            return PlexCommonVerifier.RecordProblem(filePath, "Missing or malformed title before year.");
        }

        /// <summary>
        /// Check that a space comes before the year, as in 'Title (2019)'.
        /// </summary>
        /// <param name="filePath">Full path of the file.</param>
        /// <param name="coreName">The name without its { } and [ ] blocks.</param>
        /// <param name="yearStart">Position of the opening bracket of the year.</param>
        /// <returns>True if the character before the year is a space.</returns>
        private static bool CheckSpaceBeforeYear(string filePath, string coreName, int yearStart)
        {
            if (coreName[yearStart - 1] == ' ')
                return true;

            return PlexCommonVerifier.RecordProblem(filePath, "Missing space before the year. Expected 'Movie Name (YYYY)'.");
        }

        /// <summary>
        /// Check the text after the year. It must be empty or a split part such as ' - pt1'.
        /// </summary>
        /// <param name="filePath">Full path of the file.</param>
        /// <param name="afterYear">The text after the year, trimmed.</param>
        /// <returns>True if the text is valid.</returns>
        private static bool CheckTextAfterYear(string filePath, string afterYear)
        {
            if (afterYear.Length == 0)
                return true;

            if (!afterYear.StartsWith('-'))
                return PlexCommonVerifier.RecordProblem(filePath, $"Additional text after year is technically invalid: '{afterYear}'");

            // The leading space lets the text match the ' - ' that comes before a split part. Nothing may come before it.
            bool isSplitPart = PlexCommonVerifier.TryGetSplitSetName($" {afterYear}", out string setName) && setName.Length == 0;

            if (!isSplitPart)
                return PlexCommonVerifier.RecordProblem(filePath, "Split/part tag format incorrect. Expected ' - pt1', ' - CD2', etc.");

            return true;
        }

        /// <summary>
        /// Check that the year is between 1900 and next year. This ensures that you don't
        /// have a film from the future or from a time when movies didn't exist.
        /// </summary>
        /// <param name="filePath">Full path of the file.</param>
        /// <param name="yearText">The four digits of the year.</param>
        /// <returns>True if the year is in range.</returns>
        private static bool CheckYearRange(string filePath, string yearText)
        {
            int latestYear = DateTime.Now.Year + 1;
            bool isNumber = int.TryParse(yearText, out int year);
            bool isInRange = year >= 1900 && year <= latestYear;

            if (isNumber && isInRange)
                return true;

            return PlexCommonVerifier.RecordProblem(filePath, $"Invalid year '{yearText}'. Must be between 1900 and {latestYear}");
        }

        /// <summary>
        /// Check that every { } block in one name also exists in the other, ignoring {edition-*} blocks.
        /// </summary>
        /// <param name="filePath">Full path of the file, used to record any problem.</param>
        /// <param name="name">The name whose blocks are looked up.</param>
        /// <param name="nameLabel">What the name is, for the message: "filename" or "folder".</param>
        /// <param name="otherName">The name that must hold the same blocks.</param>
        /// <param name="otherLabel">What the other name is, for the message.</param>
        /// <returns>True if every block is found in the other name.</returns>
        private static bool CheckBlocksExistIn(string filePath, string name, string nameLabel, string otherName, string otherLabel)
        {
            bool allGood = true;

            foreach (string block in PlexCommonVerifier.GetBraceBlocks(name))
            {
                if (PlexCommonVerifier.TryGetBlockParts(block, out string kind, out _) && kind == "edition")
                    continue;

                if (otherName.Contains(block, StringComparison.OrdinalIgnoreCase))
                    continue;

                PlexCommonVerifier.RecordProblem(filePath, $"Block '{block}' in {nameLabel} must also exist in {otherLabel}");
                allGood = false;
            }

            return allGood;
        }

        /// <summary>
        /// Check that the movie folder name matches the file name, ignoring [tags], {edition-*} and
        /// a split part.
        /// </summary>
        /// <param name="filePath">Full path of the file, used to record any problem.</param>
        /// <param name="fileNameNoExt">File name without its extension.</param>
        /// <param name="parentFolder">Name of the folder holding the file.</param>
        /// <returns>True if the two names match.</returns>
        private static bool CheckFolderMatchesFileName(string filePath, string fileNameNoExt, string parentFolder)
        {
            string folderCore = RemoveTags(parentFolder);
            string fileCore = RemoveSplitPart(RemoveTags(fileNameNoExt));

            if (fileCore.Equals(folderCore, StringComparison.OrdinalIgnoreCase))
                return true;

            return PlexCommonVerifier.RecordProblem(filePath, $"Folder name '{parentFolder}' does not match the filename base (ignoring optional split, {{edition-*}}, and [tags]).");
        }

        /// <summary>
        /// Remove [ ] blocks and { } blocks from a name, and close the gaps they leave. The order
        /// of tags does not matter to Plex, and CheckBlocksExistIn compares the { } blocks.
        /// </summary>
        /// <param name="name">File or folder name.</param>
        /// <returns>The name without those blocks, with single spaces.</returns>
        private static string RemoveTags(string name)
        {
            // Remove ID blocks as well as editions, so IDs in a different order still match.
            string result = PlexCommonVerifier.RemoveSquareBlocks(name);
            result = PlexCommonVerifier.RemoveBraceBlocks(result);

            return string.Join(' ', result.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        }

        /// <summary>
        /// Remove a split part such as ' - pt1' from the end of a name.
        /// </summary>
        /// <param name="name">File name without its extension.</param>
        /// <returns>The trimmed name without the split part.</returns>
        private static string RemoveSplitPart(string name)
        {
            if (PlexCommonVerifier.TryGetSplitSetName(name, out string setName))
                return setName;

            return name;
        }

        /// <summary>
        /// Check if a folder is one that holds extras for a movie. Square-bracket tags in the name are ignored.
        /// </summary>
        /// <param name="folderName">Name of the folder.</param>
        /// <returns>True if it is an extras folder.</returns>
        private static bool IsExtrasFolder(string folderName)
        {
            string cleanName = PlexCommonVerifier.RemoveSquareBlocks(folderName).Trim();

            return PlexCommonVerifier.IsExtrasFolderName(cleanName);
        }

        /// <summary>
        /// Check if two folder paths are the same folder, ignoring case.
        /// </summary>
        /// <param name="folderPath">First folder path.</param>
        /// <param name="otherFolderPath">Second folder path.</param>
        /// <returns>True if both are the same folder.</returns>
        private static bool IsSameFolder(string folderPath, string otherFolderPath)
        {
            // Trim both "/" and "\" separators, so a trailing slash on Linux and macOS does not matter.
            return string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(folderPath)),
                                 Path.TrimEndingDirectorySeparator(Path.GetFullPath(otherFolderPath)),
                                 StringComparison.OrdinalIgnoreCase);
        }
    }
}
