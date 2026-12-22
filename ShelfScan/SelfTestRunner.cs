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
    /// Runs the verifiers over the test folders and reports which files behaved as expected.
    /// </summary>
    internal sealed class SelfTestRunner
    {
        /// <summary>
        /// Runs self-tests for both movie and TV show verifiers. Reads the problems the
        /// verifiers record in Globals.Problems and prints one PASS or FAIL line per file.
        /// </summary>
        /// <returns>The exit code: 0 if every file behaved as expected, 1 if any did not, 2 if a test folder could not be run.</returns>
        public static Globals.ExitCode RunSelfTests()
        {
            Console.WriteLine();
            Console.WriteLine("Running self-tests...");

            // Define test folders relative to the base folder
            string[] testFolders =
            [
                "pass/movies",
                "pass/tv",
                "fail/movies",
                "fail/tv"
            ];

            int passed = 0, failed = 0;
            bool couldNotRun = false;

            foreach (var relativeFolder in testFolders)
            {
                Console.WriteLine();
                Console.WriteLine($"=== {relativeFolder} ===");

                // GetFullPath turns the "/" in the folder name into the platform separator
                string fullPath = Path.GetFullPath(Path.Combine(Globals.FolderToScan, relativeFolder));

                if (!Directory.Exists(fullPath))
                {
                    Console.WriteLine($"FAIL  {relativeFolder} (test folder is missing)");
                    failed++;
                    couldNotRun = true;
                    continue;
                }

                List<string> files = [];
                try
                {
                    Program.AddMediaFiles(fullPath, files, Globals.MediaExtensions);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"FAIL  {relativeFolder} (error scanning: {ex.Message})");
                    failed++;
                    couldNotRun = true;
                    continue;
                }

                files.Sort(StringComparer.OrdinalIgnoreCase);
                bool shouldPass = relativeFolder.StartsWith("pass/", StringComparison.OrdinalIgnoreCase);

                foreach (var file in files)
                {
                    if (relativeFolder.EndsWith("movies", StringComparison.OrdinalIgnoreCase))
                        PlexMovieVerifier.VerifyMovies(file, fullPath);
                    else
                        PlexShowVerifier.VerifyShow(file);

                    // The collector is the verdict: a file with no recorded problems is valid
                    bool isValid = !Globals.Problems.ContainsKey(file);
                    string shortName = Path.GetRelativePath(fullPath, file);

                    if (isValid == shouldPass)
                    {
                        Console.WriteLine($"PASS  {shortName}");
                        passed++;
                        continue;
                    }

                    Console.WriteLine($"FAIL  {shortName}");
                    if (isValid)
                        Console.WriteLine("      Expected problems but none were recorded.");
                    else
                    {
                        foreach (var message in Globals.Problems[file])
                            Console.WriteLine($"      {message}");
                    }

                    failed++;
                }
            }

            Console.WriteLine();
            Console.WriteLine($"Passed: {passed}   Failed: {failed}   Total: {passed + failed}");

            if (couldNotRun)
                return Globals.ExitCode.ProgramFailed;

            if (failed > 0)
                return Globals.ExitCode.InvalidFiles;

            return Globals.ExitCode.Passed;
        }
    }
}
