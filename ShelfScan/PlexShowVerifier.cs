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
    /// Plex verification methods for TV episode files.
    /// </summary>
    internal sealed partial class PlexShowVerifier
    {
        /// <summary>The only extras folders Plex allows inside a season folder.</summary>
        private static readonly string[] SeasonExtrasFolderNames = ["Behind The Scenes", "Deleted Scenes"];

        /// <summary>Season folder path to whether it holds a date-based file, so each folder is listed once.</summary>
        private static readonly Dictionary<string, bool> _dateBasedFolders = new(StringComparer.Ordinal);

        /// <summary>
        /// A date as a regex: YYYY-MM-DD or DD-MM-YYYY, with a month from 01 to 12. The separator
        /// can be a dash, a period or a space, and the two separators need not match.
        /// </summary>
        private const string DatePattern = "[0-9]{4}[-. ](?:0[1-9]|1[0-2])[-. ][0-9]{2}|[0-9]{2}[-. ](?:0[1-9]|1[0-2])[-. ][0-9]{4}";

        /// <summary>
        /// Main entry point to verify a TV episode file. Every problem found is recorded.
        /// </summary>
        /// <param name="filePath">Full path of the episode file.</param>
        /// <returns>True if all naming rules pass, otherwise false.</returns>
        public static bool VerifyShow(string filePath)
        {
            var parent = Directory.GetParent(filePath);

            // Extras follow their own rules, not the episode rules
            if (parent != null && PlexCommonVerifier.IsExtrasFolderName(parent.Name))
                return CheckExtrasFolder(filePath, parent);

            if (PlexCommonVerifier.HasExtraSuffix(filePath))
                return CheckInlineExtra(filePath, parent?.Name);

            string? seasonFolder = null;
            string? showFolder = null;

            if (parent != null)
            {
                seasonFolder = parent.Name;

                var grandParent = parent.Parent;
                if (grandParent != null)
                    showFolder = grandParent.FullName;
            }

            // If either folder is null, report an issue immediately
            if (string.IsNullOrEmpty(showFolder) || string.IsNullOrEmpty(seasonFolder))
                return PlexCommonVerifier.RecordProblem(filePath, "File is not in a valid TV folder structure (Show/Season).");

            bool isDateBasedShow = DetectShowType(filePath);
            bool allGood = true;

            if (!VerifyShowFolder(showFolder, filePath))
                allGood = false;

            if (!VerifySeasonFolder(seasonFolder, filePath))
                allGood = false;

            if (!VerifyEpisodeFilename(filePath, isDateBasedShow))
                allGood = false;

            if (!CheckNoIdInFileName(filePath))
                allGood = false;

            if (!CheckNoEditionInFileName(filePath))
                allGood = false;

            if (!PlexCommonVerifier.CheckSplitParts(filePath))
                allGood = false;

            if (!CheckSplitPartNumber(filePath))
                allGood = false;

            // The season number in the file name only applies to season-based shows
            if (!isDateBasedShow && !CheckSeasonNumberMatchesFolder(filePath, seasonFolder))
                allGood = false;

            return allGood;
        }

        /// <summary>
        /// Check a file in an extras folder such as Trailers. At show level every extras folder is
        /// allowed. Inside a season folder only Behind The Scenes and Deleted Scenes are.
        /// </summary>
        /// <param name="filePath">Full path of the file, used to record any problem.</param>
        /// <param name="extrasFolder">The folder holding the file.</param>
        /// <returns>True if the extras folder is in an allowed place.</returns>
        private static bool CheckExtrasFolder(string filePath, DirectoryInfo extrasFolder)
        {
            bool isSeasonExtrasFolder = Array.Exists(SeasonExtrasFolderNames, name => name.Equals(extrasFolder.Name, StringComparison.OrdinalIgnoreCase));
            bool isInSeasonFolder = extrasFolder.Parent != null && IsSeasonFolderName(extrasFolder.Parent.Name);

            if (isSeasonExtrasFolder || !isInSeasonFolder)
                return true;

            return PlexCommonVerifier.RecordProblem(filePath, $"Extras folder '{extrasFolder.Name}' is not allowed inside a season folder. Only 'Behind The Scenes' and 'Deleted Scenes' are.");
        }

        /// <summary>
        /// Check an inline extra such as 'Show - S01E01 - Title-deleted'. In a season folder it must
        /// belong to an episode, so its name needs an episode number or a date. At show level
        /// there is no episode.
        /// </summary>
        /// <param name="filePath">Full path of the file, used to record any problem.</param>
        /// <param name="parentFolder">Name of the folder holding the file, or null if there is none.</param>
        /// <returns>True if the extra is in an allowed place with a name that belongs to an episode.</returns>
        private static bool CheckInlineExtra(string filePath, string? parentFolder)
        {
            if (parentFolder == null || !IsSeasonFolderName(parentFolder))
                return true;

            string fileName = Path.GetFileNameWithoutExtension(filePath);
            bool hasEpisodeNumber = TryFindEpisodeNumber(fileName, out _, out _, out _);
            bool hasDate = ContainsDate(fileName);

            if (hasEpisodeNumber || hasDate)
                return true;

            return PlexCommonVerifier.RecordProblem(filePath, "Extra in a season folder needs an episode number such as S01E05 (or a date) before the extra suffix.");
        }

        /// <summary>
        /// Detects if the show is date-based by inspecting files in the season folder.
        /// </summary>
        /// <param name="filePath">Full path of the episode file.</param>
        /// <returns>True if a file in the season folder has a date in its name, otherwise false.</returns>
        private static bool DetectShowType(string filePath)
        {
            // Text after SxxExx is Optional_Info and Plex ignores it, so a
            // file with an episode number is season-based even if it holds a date, and so are its neighbours.
            if (TryFindEpisodeNumber(Path.GetFileNameWithoutExtension(filePath), out _, out _, out _))
                return false;

            string? seasonFolderPath = Path.GetDirectoryName(filePath);

            if (string.IsNullOrEmpty(seasonFolderPath) || !Directory.Exists(seasonFolderPath))
            {
                Globals.AddProblem(filePath, "Cannot detect season folder or folder does not exist.");
                return false;  // Early exit
            }

            // The answer is the same for every file in the folder, so list it once.
            if (!_dateBasedFolders.TryGetValue(seasonFolderPath, out bool isDateBased))
            {
                isDateBased = FolderHasDateBasedFile(seasonFolderPath);
                _dateBasedFolders[seasonFolderPath] = isDateBased;
            }

            return isDateBased;
        }

        /// <summary>
        /// Lists a season folder and looks for a file without an episode number that has a date in its name.
        /// </summary>
        /// <param name="seasonFolderPath">Full path of the season folder.</param>
        /// <returns>True if such a file is found, otherwise false.</returns>
        private static bool FolderHasDateBasedFile(string seasonFolderPath)
        {
            foreach (var file in Directory.GetFiles(seasonFolderPath))
            {
                string fileName = Path.GetFileNameWithoutExtension(file);

                if (TryFindEpisodeNumber(fileName, out _, out _, out _))
                    continue;  // Season-based file, any date in it is Optional_Info

                if (ContainsDate(fileName))
                    return true;  // Date-based
            }

            return false;  // Season-based
        }

        /// <summary>
        /// Verifies the show folder name.
        /// </summary>
        /// <param name="showFolder">Full path of the show folder.</param>
        /// <param name="filePath">Full path of the episode file, used to record any problem.</param>
        /// <returns>True if the folder name is valid, otherwise false.</returns>
        private static bool VerifyShowFolder(string showFolder, string filePath)
        {
            string folderName = Path.GetFileName(showFolder);

            if (folderName.Length == 0)
                return PlexCommonVerifier.RecordProblem(filePath, "Show folder name is empty.");

            bool allGood = true;

            if (!CheckShowFolderYear(filePath, folderName))
                allGood = false;

            if (!PlexCommonVerifier.CheckIdBlocks(filePath, folderName, "show folder"))
                allGood = false;

            if (!PlexCommonVerifier.CheckNoSquareBracketIds(filePath, folderName, "show folder"))
                allGood = false;

            return allGood;
        }

        /// <summary>
        /// Check the year in a show folder name, such as 'Show (2019) {tmdb-123}'. A show folder
        /// does not need a year. If the last bracketed text starts with a digit it is taken to be
        /// a year: it must be four digits, with a space before it.
        /// </summary>
        /// <param name="filePath">Full path of the episode file, used to record any problem.</param>
        /// <param name="folderName">Name of the show folder.</param>
        /// <returns>True if there is no year, or the year is valid.</returns>
        private static bool CheckShowFolderYear(string filePath, string folderName)
        {
            string coreName = PlexCommonVerifier.RemoveBraceBlocks(folderName);
            coreName = PlexCommonVerifier.RemoveSquareBlocks(coreName).Trim();

            int open = coreName.LastIndexOf('(');
            if (open < 0)
                return true;

            int close = coreName.IndexOf(')', open);
            if (close < 0)
                return true;

            string insideBrackets = coreName[(open + 1)..close];

            // Text such as (UK) is part of the title, not a year
            if (insideBrackets.Length == 0 || !char.IsAsciiDigit(insideBrackets[0]))
                return true;

            bool allGood = true;

            if (insideBrackets.Length != 4 || !PlexCommonVerifier.IsAllDigits(insideBrackets))
                allGood = PlexCommonVerifier.RecordProblem(filePath, $"Invalid year '({insideBrackets})' in the show folder name. A year must be four digits, as in 'Show Name (2019)'.");

            if (open == 0 || coreName[open - 1] != ' ')
                allGood = PlexCommonVerifier.RecordProblem(filePath, "Missing space before the year in the show folder name. Expected 'Show Name (2019)'.");

            return allGood;
        }

        /// <summary>
        /// Check that the episode file name holds no show ID. Show IDs go in the show folder name.
        /// </summary>
        /// <param name="filePath">Full path of the episode file, used to record any problem.</param>
        /// <returns>True if the file name has no IMDb, TMDB or TVDB ID.</returns>
        private static bool CheckNoIdInFileName(string filePath)
        {
            bool allGood = true;

            foreach (string block in PlexCommonVerifier.GetBraceBlocks(Path.GetFileNameWithoutExtension(filePath)))
            {
                // Every known kind except an edition is an ID
                if (!PlexCommonVerifier.TryGetBlockParts(block, out string kind, out _) || kind == "edition")
                    continue;

                PlexCommonVerifier.RecordProblem(filePath, $"Show ID '{block}' belongs in the show folder name, not the episode file name.");
                allGood = false;
            }

            return allGood;
        }

        /// <summary>
        /// Check that the episode file name holds no edition. Plex supports editions for movies only.
        /// </summary>
        /// <param name="filePath">Full path of the episode file, used to record any problem.</param>
        /// <returns>True if the file name has no {edition-...} block.</returns>
        private static bool CheckNoEditionInFileName(string filePath)
        {
            bool allGood = true;

            foreach (string block in PlexCommonVerifier.GetBraceBlocks(Path.GetFileNameWithoutExtension(filePath)))
            {
                if (!PlexCommonVerifier.TryGetBlockParts(block, out string kind, out _) || kind != "edition")
                    continue;

                PlexCommonVerifier.RecordProblem(filePath, $"Edition '{block}' is not allowed in a TV episode name. Plex supports editions for movies only.");
                allGood = false;
            }

            return allGood;
        }

        /// <summary>
        /// Verifies the season folder name (Season XX or Specials).
        /// </summary>
        /// <param name="seasonFolder">Name of the season folder.</param>
        /// <param name="filePath">Full path of the episode file, used to record any problem.</param>
        /// <returns>True if the folder name is valid, otherwise false.</returns>
        private static bool VerifySeasonFolder(string seasonFolder, string filePath)
        {
            if (IsSeasonFolderName(seasonFolder))
                return true;

            return PlexCommonVerifier.RecordProblem(filePath, $"Season folder name '{seasonFolder}' is invalid. Expected: 'Season X' (any number of digits) or 'Specials'.");
        }

        /// <summary>
        /// Check if a folder name is Season followed by a space and a number, or Specials.
        /// Case is ignored.
        /// </summary>
        /// <param name="folderName">Name of the folder.</param>
        /// <returns>True if the name has one of those forms.</returns>
        private static bool IsSeasonFolderName(string folderName)
        {
            if (folderName.Equals("Specials", StringComparison.OrdinalIgnoreCase))
                return true;

            return SeasonFolderRegex().IsMatch(folderName);
        }

        /// <summary>
        /// Matches a whole season folder name such as "Season 03", ignoring case. Group 1 is the
        /// season digits.
        /// </summary>
        /// <returns>The regex.</returns>
        [GeneratedRegex(@"^Season ([0-9]+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex SeasonFolderRegex();

        /// <summary>
        /// Verifies episode filename: season-based, multi-episode or date-based.
        /// </summary>
        /// <param name="filePath">Full path of the episode file.</param>
        /// <param name="isDateBasedShow">True if the show is named by date rather than by season and episode.</param>
        /// <returns>True if the file name is valid, otherwise false.</returns>
        private static bool VerifyEpisodeFilename(string filePath, bool isDateBasedShow)
        {
            string fileName = Path.GetFileNameWithoutExtension(filePath);

            if (isDateBasedShow)
                return CheckDateBasedName(filePath, fileName);

            // Season-based. The multi-episode check needs the main episode number to be there
            if (!CheckEpisodeNumber(filePath, fileName))
                return false;

            if (!CheckSeparatorBeforeEpisode(filePath, fileName))
                return false;

            return CheckMultiEpisodeForm(filePath, fileName);
        }

        /// <summary>
        /// Check that a date-based name is the show name, then a date, then optional text, each
        /// separated by ' - ' or an en dash with a space either side. The date can use dashes, periods or spaces, and
        /// its month must be 1 to 12.
        /// </summary>
        /// <param name="filePath">Full path of the episode file, used to record any problem.</param>
        /// <param name="fileName">File name without its extension.</param>
        /// <returns>True if the name has that form.</returns>
        private static bool CheckDateBasedName(string filePath, string fileName)
        {
            if (DateBasedNameRegex().IsMatch(fileName))
                return true;

            return PlexCommonVerifier.RecordProblem(filePath, "Invalid date-based episode filename. Expected format: 'Show Name - YYYY-MM-DD - Optional Info.ext' or 'Show Name - DD-MM-YYYY - Optional Info.ext', with a month from 1 to 12.");
        }

        /// <summary>
        /// Matches a whole date-based name: a show name, a date, then optional text, each separated
        /// by a dash or an en dash with a space either side. A show name that holds ' - ' is fine.
        /// Text after the date needs at least one character.
        /// </summary>
        /// <returns>The regex.</returns>
        [GeneratedRegex($"^.+ [-\u2013] (?:{DatePattern})( [-\u2013] .+)?$", RegexOptions.CultureInvariant)]
        private static partial Regex DateBasedNameRegex();

        /// <summary>
        /// Check that the name holds a season and episode number such as S01E05.
        /// </summary>
        /// <param name="filePath">Full path of the episode file, used to record any problem.</param>
        /// <param name="fileName">File name without its extension.</param>
        /// <returns>True if the name has one.</returns>
        private static bool CheckEpisodeNumber(string filePath, string fileName)
        {
            if (TryFindEpisodeNumber(fileName, out _, out _, out _))
                return true;

            return PlexCommonVerifier.RecordProblem(filePath, "Invalid main episode number. Expected format 'SXXEYY'.");
        }

        /// <summary>
        /// Check that no underscore separates the show name from the episode number, as in
        /// 'Show_S01E05' or 'Show_-_S01E05'. An underscore inside the show name is allowed (Richard's ruling).
        /// </summary>
        /// <param name="filePath">Full path of the episode file, used to record any problem.</param>
        /// <param name="fileName">File name without its extension.</param>
        /// <returns>True if no underscore sits in the separator before the episode number.</returns>
        private static bool CheckSeparatorBeforeEpisode(string filePath, string fileName)
        {
            if (!UnderscoreBeforeEpisodeRegex().IsMatch(fileName))
                return true;

            return PlexCommonVerifier.RecordProblem(filePath, "Underscore before the episode number. Expected format: 'Show Name - S01E05 - Optional Info.ext'.");
        }

        /// <summary>
        /// Matches an underscore followed only by spaces, dots, dashes or more underscores, then a
        /// season and episode number such as S01E05.
        /// </summary>
        /// <returns>The regex.</returns>
        [GeneratedRegex(@"_[ _.\-\u2013]*S[0-9]+E[0-9]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex UnderscoreBeforeEpisodeRegex();

        /// <summary>
        /// Check a multi-episode name such as S01E05-E06. A second episode needs a dash and an E
        /// straight after the first episode number, with any number of digits, and it must not
        /// be lower than the first.
        /// </summary>
        /// <param name="filePath">Full path of the episode file, used to record any problem.</param>
        /// <param name="fileName">File name without its extension.</param>
        /// <returns>True if the name is a single episode or a valid multi-episode range.</returns>
        private static bool CheckMultiEpisodeForm(string filePath, string fileName)
        {
            TryFindEpisodeNumber(fileName, out _, out int firstEpisode, out int numberEnd);
            string afterNumber = fileName[numberEnd..];

            // S01E05E06 has no dash - this is actually a useful way to hide the second episode from Plex
            // but, technically, it is not a valid multi-episode format, so report it as a problem.
            if (EpisodeWithoutDashRegex().IsMatch(afterNumber))
                return PlexCommonVerifier.RecordProblem(filePath, "Invalid multi-episode format. A second episode needs a dash, as in 'S01E05-E06'.");

            if (!afterNumber.StartsWith('-'))
                return true;

            if (!TryGetDashEpisode(afterNumber, out int lastEpisode))
                return PlexCommonVerifier.RecordProblem(filePath, "Invalid multi-episode format. Expected '-Exx' after main episode number.");

            if (lastEpisode >= firstEpisode)
                return true;

            return PlexCommonVerifier.RecordProblem(filePath, $"Invalid multi-episode range. The last episode (E{lastEpisode}) is lower than the first (E{firstEpisode}).");
        }

        /// <summary>
        /// Check that a split word such as pt at the end of the name has a number, as in pt1.
        /// </summary>
        /// <param name="filePath">Full path of the episode file, used to record any problem.</param>
        /// <returns>True if the name does not end with a split word on its own.</returns>
        private static bool CheckSplitPartNumber(string filePath)
        {
            string fileName = Path.GetFileNameWithoutExtension(filePath);

            if (!PlexCommonVerifier.TryGetTrailingSplitWord(fileName, out string splitWord))
                return true;

            return PlexCommonVerifier.RecordProblem(filePath, $"Split part '{splitWord}' needs a number, such as '{splitWord}1'.");
        }

        /// <summary>
        /// Check that the season number in the file name agrees with the season folder.
        /// Specials is season 0. A season 0 file needs a Season 0 or Season 00 folder.
        /// </summary>
        /// <param name="filePath">Full path of the episode file, used to record any problem.</param>
        /// <param name="seasonFolder">Name of the season folder.</param>
        /// <returns>True if the numbers agree, or the file name has no episode number.</returns>
        private static bool CheckSeasonNumberMatchesFolder(string filePath, string seasonFolder)
        {
            string fileName = Path.GetFileNameWithoutExtension(filePath);

            if (!TryFindEpisodeNumber(fileName, out int seasonFromFile, out _, out _))
                return true;

            if (seasonFolder.Equals("Specials", StringComparison.OrdinalIgnoreCase))
                return CheckSpecialsFolder(filePath, seasonFromFile);

            // A folder with no season number is reported by the season folder check
            if (!TryGetSeasonNumber(seasonFolder, out int seasonFromFolder))
                return true;

            if (seasonFromFile == 0)
                return CheckZeroSeasonFolder(filePath, seasonFolder);

            if (seasonFromFile == seasonFromFolder)
                return true;

            return PlexCommonVerifier.RecordProblem(filePath, $"Mismatched season number. Folder says '{seasonFolder}', but filename says 'S{seasonFromFile:D2}'.");
        }

        /// <summary>
        /// Check that a file in the Specials folder is season 0.
        /// </summary>
        /// <param name="filePath">Full path of the episode file, used to record any problem.</param>
        /// <param name="seasonFromFile">Season number in the file name.</param>
        /// <returns>True if the season is 0.</returns>
        private static bool CheckSpecialsFolder(string filePath, int seasonFromFile)
        {
            if (seasonFromFile == 0)
                return true;

            return PlexCommonVerifier.RecordProblem(filePath, $"Mismatched season number. Folder is 'Specials', but filename says 'S{seasonFromFile:D2}'.");
        }

        /// <summary>
        /// Check that a season 0 file is in a Season 0 or Season 00 folder.
        /// </summary>
        /// <param name="filePath">Full path of the episode file, used to record any problem.</param>
        /// <param name="seasonFolder">Name of the season folder.</param>
        /// <returns>True if the folder is Season 0 or Season 00.</returns>
        private static bool CheckZeroSeasonFolder(string filePath, string seasonFolder)
        {
            bool isSeason0 = seasonFolder.Equals("Season 0", StringComparison.OrdinalIgnoreCase);
            bool isSeason00 = seasonFolder.Equals("Season 00", StringComparison.OrdinalIgnoreCase);

            if (isSeason0 || isSeason00)
                return true;

            return PlexCommonVerifier.RecordProblem(filePath, $"Filename has S00, but folder '{seasonFolder}' is not a valid zero-season folder.");
        }

        /// <summary>
        /// Find the first season and episode number in a name, such as S01E05. Case is ignored.
        /// Both numbers can have any number of digits.
        /// </summary>
        /// <param name="name">The name to search.</param>
        /// <param name="season">The season number, if found.</param>
        /// <param name="episode">The episode number, if found.</param>
        /// <param name="numberEnd">The position just after the episode number, if found.</param>
        /// <returns>True if the name has a season and episode number.</returns>
        private static bool TryFindEpisodeNumber(string name, out int season, out int episode, out int numberEnd)
        {
            season = 0;
            episode = 0;
            numberEnd = 0;

            Match match = EpisodeNumberRegex().Match(name);
            if (!match.Success)
                return false;

            // A number too big for an int is not a usable episode number
            if (!int.TryParse(match.Groups[1].Value, out season) || !int.TryParse(match.Groups[2].Value, out episode))
                return false;

            numberEnd = match.Index + match.Length;
            return true;
        }

        /// <summary>
        /// Matches a season and episode number such as S01E05, ignoring case. Group 1 is the
        /// season digits and group 2 the episode digits. The logic here is that, when you move from
        /// season/episode 99 to 100, you don't have to go back and rename all the previous files to
        /// have three digits - so it must be the same when moving from 9 to 10 or 999 to 1000.
        /// </summary>
        /// <returns>The regex.</returns>
        [GeneratedRegex(@"S([0-9]+)E([0-9]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex EpisodeNumberRegex();

        /// <summary>
        /// Find the season number in a folder name such as 'Season 03'. Case is ignored.
        /// </summary>
        /// <param name="folderName">Name of the folder.</param>
        /// <param name="season">The season number, if found.</param>
        /// <returns>True if the whole name is the word Season, a space and a number.</returns>
        private static bool TryGetSeasonNumber(string folderName, out int season)
        {
            season = 0;

            Match match = SeasonFolderRegex().Match(folderName);
            if (!match.Success)
                return false;

            return int.TryParse(match.Groups[1].Value, out season);
        }

        /// <summary>
        /// Read a second episode from the start of text, such as -E06 or -E2. Case is ignored.
        /// </summary>
        /// <param name="text">The text after the first episode number.</param>
        /// <param name="episode">The second episode number, if found.</param>
        /// <returns>True if the text starts with a dash, an E and at least one digit.</returns>
        private static bool TryGetDashEpisode(string text, out int episode)
        {
            episode = 0;

            Match match = DashEpisodeRegex().Match(text);
            if (!match.Success)
                return false;

            return int.TryParse(match.Groups[1].Value, out episode);
        }

        /// <summary>
        /// Matches a second episode at the start of text, such as -E06, ignoring case. Group 1 is
        /// the episode digits.
        /// </summary>
        /// <returns>The regex.</returns>
        [GeneratedRegex(@"^-E([0-9]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex DashEpisodeRegex();

        /// <summary>
        /// Matches a second episode with no dash at the start of text, such as E06 in S01E05E06,
        /// ignoring case.
        /// </summary>
        /// <returns>The regex.</returns>
        [GeneratedRegex(@"^E[0-9]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex EpisodeWithoutDashRegex();

        /// <summary>
        /// Check if a name holds a date anywhere in it.
        /// </summary>
        /// <param name="text">The text to search.</param>
        /// <returns>True if a date is found.</returns>
        private static bool ContainsDate(string text)
        {
            return DateRegex().IsMatch(text);
        }

        /// <summary>
        /// Matches a date such as 2019-03-27 or 27-03-2019 anywhere in a name. The month must be
        /// 01 to 12.
        /// </summary>
        /// <returns>The regex.</returns>
        [GeneratedRegex(DatePattern, RegexOptions.CultureInvariant)]
        private static partial Regex DateRegex();
    }
}
