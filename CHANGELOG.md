# ShelfScan changelog

### 0.7.0 (22 December 2026)
- Many more Plex naming rules are now checked, including IDs, years, edition names, split files and multi-episode names.
- Some of ShelfScan's own rules have been relaxed, in line with the Plex documentation: underscores in titles, all of Plex's extras folders and suffixes, season folders in any case, text after the episode number, tags in any order, and more date formats.
- ShelfScan now requires the .NET 10 runtime as .NET 8 is no longer supported.
- More video files are now scanned: `.m4v`, `.mov`, `.wmv`, `.ts`, `.mpg`, `.mpeg`, `.flv` and `.iso` as well as `.mkv`, `.mp4` and `.avi`.
- The report now lists each file once (sorted by path) with all of its problems.
- NAS and system folders (such as `@eaDir` and `#recycle`), symbolic links and folders that can't be read are now skipped and listed, instead of causing duplicates or ending the scan.
- Errors are handled more gracefully: a problem with one file, an unexpected error, redirected output, an empty folder or a bad command line now give a clear error message.
- Exit codes are now returned, depending on the outcome of the tests.
- The Windows-style `/t`, `/p`, `/s` and `/?` options have been removed, so only `-` and `--` options are accepted. This also fixes absolute paths such as `/mnt/movies` being rejected on Linux and macOS.
- Minor output, help and documentation changes.
- Various items of code cleaned up.
- Updated test data.

### 0.6.0 (26 October 2025)
- Fixed issue where ignored tags at the end of a filename were incorrectly causing parent folder validation to fail.
- Fixed issue where mismatched season numbers between folders and files were not being flagged.
- Added more detailed error messages for invalid movie filenames.
- Added warning when `[...]` is incorrectly used for `imdb`, `tmdb`, `tvdb`, and `edition` tags.
- Changed command line options to be more scalable, now use `-t` (`--type`) to force library type.
- Added `-p` (`--pass`) option to display files that pass verification.
- Added `-s` (`--selftest`) option to run automated tests on dummy content (test files available in repo)
- Updated test data.

### 0.5.0 (02 October 2025)
- Rewrote movie verification to improve brace handling, allow `{}` tags in any order, and parse filenames with optional split parts (`ptX` etc).
- Fixed featurette detection
- Removed "Plex Versions" from validation
- Fixed date formats with periods/spaces
- Fixed season parsing with 4-digit years
- Fixed incorrect `.avi` rejection
- Added percentage score and motivational message
- Added fictional test library (passing & failing) to the source code

### 0.0.1 (30 September 2025)
- Initial release.
