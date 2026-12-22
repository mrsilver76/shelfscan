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

using System.Reflection;

namespace ShelfScan
{
    /// <summary>
    /// Settings and state shared between the classes.
    /// </summary>
    internal sealed class Globals
    {
        #region User defined settings

        /// <summary>Folder to scan for content</summary>
        public static string FolderToScan { get; set; } = "";

        /// <summary>If set to true then files that pass testing will be shown</summary>
        public static bool ShowPasses { get; set; }

        /// <summary>If set to true, then perform self-test mode (for development only)</summary>
        public static bool SelfTest { get; set; }

        /// <summary>Type of media being scanned: "movie" or "tv"</summary>
        public static string MediaType { get; set; } = "";

        #endregion

        #region Internal settings

        /// <summary>If set to false, file names are written without colour. Set when the console encoding could not be changed, which suggests an unusual console.</summary>
        public static bool UseColour { get; set; } = true;

        /// <summary>Version of this application.</summary>
        public static Version AppVersion { get; } = Assembly.GetExecutingAssembly().GetName().Version!;

        /// <summary>Extensions of the video files that are scanned, with the leading dot.</summary>
        public static readonly string[] MediaExtensions = [".mkv", ".mp4", ".avi", ".m4v", ".mov", ".wmv", ".ts", ".mpg", ".mpeg", ".flv", ".iso"];

        /// <summary>Folders that are never scanned (Plex, NAS and system folders), matched by name, ignoring case.</summary>
        public static readonly string[] SkippedFolders = ["Plex Versions", "@eaDir", "#recycle", "$RECYCLE.BIN", "System Volume Information", "lost+found"];

        /// <summary>Prefix of folders that are never scanned (Linux trash folders such as .Trash-1000).</summary>
        public const string SkippedFolderPrefix = ".Trash-";

        /// <summary>Exit codes returned to the shell.</summary>
        public enum ExitCode
        {
            /// <summary>The scan completed and every file passed.</summary>
            Passed = 0,

            /// <summary>The scan completed and found invalid files (or a self-test failed).</summary>
            InvalidFiles = 1,

            /// <summary>ShelfScan could not do the job (usage error, missing test folder, exception).</summary>
            ProgramFailed = 2
        }

        /// <summary>Problems found by the verifiers: full path of the file, then its messages in the order found.</summary>
        public static Dictionary<string, List<string>> Problems { get; } = [];

        #endregion

        /// <summary>
        /// Record a problem found with a file. A file can have more than one.
        /// </summary>
        /// <param name="path">Full path of the file.</param>
        /// <param name="message">What is wrong with it.</param>
        public static void AddProblem(string path, string message)
        {
            if (!Problems.TryGetValue(path, out var messages))
            {
                messages = [];
                Problems[path] = messages;
            }

            messages.Add(message);
        }
    }
}
