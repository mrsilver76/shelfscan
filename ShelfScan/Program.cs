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

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ShelfScan
{
    /// <summary>
    /// Entry point: finds the media files, runs the verifiers and prints the report.
    /// </summary>
    internal sealed partial class Program
    {
        /// <summary>
        /// Runs the scan and returns the exit code: 0 all files passed, 1 invalid files found,
        /// 2 the program could not do the job. A usage error ends the program in place with 2.
        /// </summary>
        /// <param name="args">Command line arguments.</param>
        /// <returns>The exit code.</returns>
        static int Main(string[] args)
        {
            // Let's go UTF8
            try
            {
                Console.OutputEncoding = Encoding.UTF8;
            }
            catch (IOException)
            {
                // Terminal doesn't support UTF8, which we'll ignore but also assume
                // it probably won't support colour either.
                Globals.UseColour = false;
            }

            try
            {
                return (int)ScanFolder(args);
            }
            catch (Exception ex)
            {
                // Nothing else should end the program with a stack trace, so say what happened and fail
                Console.WriteLine();
                Console.WriteLine($"Error: ShelfScan stopped unexpectedly: {ex.Message}");
                return (int)Globals.ExitCode.ProgramFailed;
            }
        }

        /// <summary>
        /// Scans the folder given on the command line and prints the report.
        /// </summary>
        /// <param name="args">Command line arguments.</param>
        /// <returns>0 if every file passed or none were found, 1 if invalid files were found, 2 if the scan failed.</returns>
        private static Globals.ExitCode ScanFolder(string[] args)
        {
            // Parse command line arguments
            CommandLineParser.ParseArguments(args);

            // Show the header with GPL notice
            ShowHeader(true);

            if (Globals.SelfTest)
                return SelfTestRunner.RunSelfTests();

            // Get all video files (see Globals.MediaExtensions) recursively. In the future we may add music.
            Console.WriteLine();
            Console.WriteLine($"Searching for content in {Globals.FolderToScan}...");

            List<string> files = [];
            try
            {
                AddMediaFiles(Globals.FolderToScan, files, Globals.MediaExtensions);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error scanning files: {ex.Message}");
                return Globals.ExitCode.ProgramFailed;
            }

            // If no override type defined, then try to auto-detect based on folder structure
            if (string.IsNullOrEmpty(Globals.MediaType))
                Globals.MediaType = GuessMediaType(files);

            // Nothing to check
            if (files.Count == 0)
            {
                Console.WriteLine();
                Console.WriteLine("No media files found.");
                return Globals.ExitCode.Passed;
            }

            // Now process each file
            int total = files.Count;
            int validCount = 0;
            int invalidCount = 0;
            bool isValid;

            Console.WriteLine();
            Console.WriteLine($"========= BEGIN {Globals.MediaType.ToUpper(CultureInfo.CurrentCulture)} REPORT =========");

            // Show some disclaimer text
            Console.WriteLine();
            Console.WriteLine("Beta notice:");
            Console.WriteLine();
            Console.WriteLine($"This tool is an early beta (v{Globals.AppVersion.Major}.{Globals.AppVersion.Minor}.{Globals.AppVersion.Revision}). There may be mistakes in the logic.");
            Console.WriteLine("If you encounter any issues or incorrect results, please report them on GitHub.");
            Console.WriteLine();
            Console.WriteLine("Strict file format checking:");
            Console.WriteLine();
            Console.WriteLine("File format checks are very strict. A file marked as invalid in this report");
            Console.WriteLine("does not necessarily mean there is a problem with it in Plex.");
            Console.WriteLine();
            Console.WriteLine("Resources:");
            Console.WriteLine();
            Console.WriteLine("- https://support.plex.tv/articles/naming-and-organizing-your-tv-show-files/");
            Console.WriteLine("- https://support.plex.tv/articles/naming-and-organizing-your-movie-media-files/");
            Console.WriteLine();

            // Loop through each file and verify
            foreach (var file in files)
            {
                try
                {
                    if (Globals.MediaType == "movie")
                        isValid = PlexMovieVerifier.VerifyMovies(file, Globals.FolderToScan);
                    else
                        isValid = PlexShowVerifier.VerifyShow(file);
                }
                catch (Exception ex)
                {
                    // One unreadable file must not lose the whole report, so record it and carry on
                    Globals.AddProblem(file, $"Could not be checked: {ex.Message}");
                    isValid = false;
                }

                // Tally results
                if (isValid)
                    validCount++;
                else
                    invalidCount++;
            }

            // The verifiers only record problems, so write them out now
            ReportGenerator.WriteTextReport(files);

            // Show summary
            Console.WriteLine("Summary:");
            Console.WriteLine();
            Console.WriteLine($"Invalid files:        {invalidCount,6:N0}");
            Console.WriteLine($"Valid files:          {validCount,6:N0}");
            Console.WriteLine($"Total files checked:  {total,6:N0}");

            // A bit of fun
            float pc = (float)(validCount * 100.0) / (float)total;
            string niceMessage = pc switch
            {
                >= 100.0f => "(perfect score!)",
                >= 95.0f => "(excellent!)",
                >= 90.0f => "(great job!)",
                >= 85.0f => "(good effort)",
                _ => ""
            };
            string correctness = $"Correctness:          {pc,6:N2}%";
            if (niceMessage.Length > 0)
                correctness += " " + niceMessage;

            Console.WriteLine(correctness);

            Console.WriteLine();
            Console.WriteLine($"========== END {Globals.MediaType.ToUpper(CultureInfo.CurrentCulture)} REPORT ==========");

            if (invalidCount > 0)
                return Globals.ExitCode.InvalidFiles;

            return Globals.ExitCode.Passed;
        }

        /// <summary>
        /// Simple heuristic to guess if the folder contains movies or TV shows. The
        /// user can override this with a command line argument.
        /// </summary>
        /// <param name="files">Full paths of the media files found.</param>
        /// <returns>"tv" if any path contains an SxxExx pattern, otherwise "movie".</returns>
        private static string GuessMediaType(List<string> files)
        {
            // Look for SxxExx patterns in filenames to indicate TV shows
            foreach (var file in files)
                if (TvEpisodeRegex().IsMatch(file))
                    return "tv";

            // Default to movie
            return "movie";
        }

        /// <summary>
        /// Matches an SxxExx pattern with one or two digits each, such as S1E5 or s01e05, ignoring
        /// case. It is only a guess at the media type, so it is looser than the TV episode check.
        /// </summary>
        /// <returns>The regex.</returns>
        [GeneratedRegex(@"S\d{1,2}E\d{1,2}", RegexOptions.IgnoreCase)]
        private static partial Regex TvEpisodeRegex();

        /// <summary>
        /// Display the application header. If showGPL is true, also show the GPL license notice.
        /// </summary>
        /// <param name="showGPL">True to show the licence notice under the version line.</param>
        public static void ShowHeader(bool showGPL = false)
        {
            Console.WriteLine($"ShelfScan v{Globals.AppVersion.Major}.{Globals.AppVersion.Minor}.{Globals.AppVersion.Revision} - Scans a media library for Plex naming compliance.");
            if (showGPL)
            {
                Console.WriteLine("http://github.com/mrsilver76/shelfscan/");
                Console.WriteLine();
                Console.WriteLine("This program is free software: you can redistribute it and/or modify");
                Console.WriteLine("it under the terms of the GNU General Public License as published by");
                Console.WriteLine("the Free Software Foundation, either version 2 of the License, or");
                Console.WriteLine("(at your option) any later version.");
            }
        }

        /// <summary>
        /// Add all media files in the specified folder and its subfolders to the list. Ignores
        /// any folder in Globals.SkippedFolders. A folder that cannot be read is reported and skipped,
        /// and the scan carries on with the rest.
        /// </summary>
        /// <param name="folder">Root folder.</param>
        /// <param name="files">List to add files to.</param>
        /// <param name="extensions">Extensions to include, with the leading dot.</param>
        public static void AddMediaFiles(string folder, List<string> files, IEnumerable<string> extensions)
        {
            List<string> subFolders = [];
            List<string> folderFiles = [];

            try
            {
                // AddRange forces any access error to happen here
                subFolders.AddRange(Directory.EnumerateDirectories(folder));
                folderFiles.AddRange(Directory.EnumerateFiles(folder));
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Skipped (cannot read): {folder} ({ex.Message})");
                return;
            }

            foreach (var dir in subFolders)
            {
                // Skip Plex, NAS and system folders and all their subfolders
                string dirName = Path.GetFileName(dir);
                bool isSkippedName = Globals.SkippedFolders.Contains(dirName, StringComparer.OrdinalIgnoreCase);
                bool isTrashFolder = dirName.StartsWith(Globals.SkippedFolderPrefix, StringComparison.OrdinalIgnoreCase);

                if (isSkippedName || isTrashFolder)
                    continue;

                // A link can point back up the tree and make the scan count files over and over
                if (new DirectoryInfo(dir).LinkTarget != null)
                {
                    Console.WriteLine($"Skipped (symbolic link): {dir}");
                    continue;
                }

                AddMediaFiles(dir, files, extensions);
            }

            // Collect files in this folder
            foreach (var file in folderFiles)
            {
                string ext = Path.GetExtension(file);
                if (!string.IsNullOrEmpty(ext) && extensions.Contains(ext, StringComparer.OrdinalIgnoreCase))
                    files.Add(file);
            }
        }
    }
}
