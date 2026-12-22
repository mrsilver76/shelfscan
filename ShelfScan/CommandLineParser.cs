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

using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace ShelfScan
{
    /// <summary>
    /// Handle command line parsing for ShelfScan.
    /// </summary>
    internal sealed class CommandLineParser
    {
        /// <summary>
        /// Parses command line arguments.
        /// </summary>
        /// <param name="args">Command line arguments.</param>
        public static void ParseArguments(string[] args)
        {
            if (args.Length == 0)
                DisplayUsage();

            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i].ToLower(CultureInfo.InvariantCulture);

                if (arg == "--help" || arg == "-h")
                    DisplayUsage();
                else if (arg == "-t" || arg == "--type")
                {
                    if (i + 1 < args.Length)
                    {
                        string key = args[i + 1].ToLower(CultureInfo.InvariantCulture);
                        if (key.Length > 2)
                            key = key[..2];  // Normalise to first 2 letters
                        switch (key)
                        {
                            case "mo":  // movie(s)
                            case "fi":  // film(s)
                                Globals.MediaType = "movie";
                                break;
                            case "tv":  // tv
                            case "sh":  // show(s)
                            case "te":  // television
                                Globals.MediaType = "tv";
                                break;
                            default:    // unknown
                                DisplayUsage($"Unknown media type override '{args[i + 1]}'. Use 'movie' or 'tv'.");
                                break;  // Not reached, left to keep compiler happy
                        }
                        i++;  // Skip next argument as it has been processed
                    }
                    else
                        DisplayUsage("Missing media type after type switch.");
                }
                else if (arg == "-p" || arg == "--pass")
                    Globals.ShowPasses = true;
                else if (arg == "-s" || arg == "--selftest" || arg == "--self-test")
                    Globals.SelfTest = true;
                else if (arg.StartsWith('-'))
                    DisplayUsage($"Unknown option '{args[i]}'.");
                else
                {
                    // Assume it's a folder path
                    if (!Directory.Exists(args[i]))
                        DisplayUsage($"Folder '{args[i]}' does not exist.");

                    if (Globals.FolderToScan != "")
                        DisplayUsage($"Only one folder can be scanned, but both '{Globals.FolderToScan}' and '{args[i]}' were given.");

                    Globals.FolderToScan = args[i];
                }
            }

            if (Globals.FolderToScan == "")
                DisplayUsage("No folder specified.");
        }

        /// <summary>
        /// Display usage information and exit. If an error message is provided, show that too
        /// and exit with Globals.ExitCode.ProgramFailed (2). This method never returns.
        /// </summary>
        /// <param name="errorMessage">Error to show under the usage, or empty to show the usage alone.</param>
        [DoesNotReturn]
        private static void DisplayUsage(string errorMessage = "")
        {
            Console.WriteLine("Usage: ShelfScan <folder> [options]");
            if (errorMessage == "")
                Program.ShowHeader(true);
            else
                Program.ShowHeader();
            PrintOptionsWithDescriptions();

            if (!string.IsNullOrEmpty(errorMessage))
            {
                Console.WriteLine();
                Console.WriteLine($"Error: {errorMessage}");
                Environment.Exit((int)Globals.ExitCode.ProgramFailed);
            }

            Environment.Exit((int)Globals.ExitCode.Passed);
        }

        /// <summary>
        /// Prints the options in sections, each with its description. The descriptions line up in a
        /// column and wrap to the console width.
        /// </summary>
        private static void PrintOptionsWithDescriptions()
        {
            Dictionary<string, (string Option, string Description)[]> sections = new()
            {
                ["Mandatory"] =
                [
                    ("<folder>", "Folder of content to scan.")
                ],

                ["Optional"] =
                [
                    ("-t, --type <type>", "Override the auto-detected content type. The type can be 'movie' or 'tv'."),
                    ("-p, --pass", "Show files that pass verification."),
                    ("-s, --selftest", "Run the self-test (for development only). The folder must be the base test folder."),
                    ("-h, --help", "Show this help message.")
                ]
            };

            int wrapWidth = ReportGenerator.GetWrapWidth();

            // The longest option decides where the descriptions start, with a gap of 2
            int firstColWidth = 0;
            foreach (var section in sections.Values)
                foreach (var (option, _) in section)
                    firstColWidth = Math.Max(firstColWidth, option.Length);
            firstColWidth += 2;

            // Wrapped lines start under the description, after the 1-character indent and the option column
            int descriptionIndent = firstColWidth + 1;

            foreach (var (header, options) in sections)
            {
                Console.WriteLine();
                Console.WriteLine(header + ":");

                foreach (var (option, description) in options)
                {
                    var lines = ReportGenerator.WrapText(description, descriptionIndent, wrapWidth);
                    Console.WriteLine(" " + option.PadRight(firstColWidth) + lines[0]);

                    foreach (var line in lines.Skip(1))
                        Console.WriteLine(new string(' ', descriptionIndent) + line);
                }
            }
        }
    }
}
