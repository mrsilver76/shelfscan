# <img src="https://raw.githubusercontent.com/mrsilver76/shelfscan/refs/heads/main/ShelfScan/ShelfScan.ico" width="48" height="48"> ShelfScan

<p><img src="https://img.shields.io/badge/Windows-supported-0078D6?logo=windows&logoColor=white" alt="Windows"> <img src="https://img.shields.io/badge/Linux-supported-FCC624?logo=linux&logoColor=black" alt="Linux"> <img src="https://img.shields.io/badge/macOS-supported-000000?logo=apple&logoColor=white" alt="macOS"> <img src="https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet&logoColor=white" alt=".NET 10.0">
<img src="https://img.shields.io/github/license/mrsilver76/shelfscan?logo=gnu&logoColor=white" alt="GPL License"> <img src="https://img.shields.io/github/v/release/mrsilver76/shelfscan" alt="Latest release"> <img src="https://img.shields.io/github/downloads/mrsilver76/shelfscan/total" alt="total downloads"></p>

_A cross-platform command line tool (Windows, Linux, macOS) that scans a media library and reports files and folders that break Plex's naming rules for movies and TV shows._

> [!NOTE]
> ShelfScan is strict. It follows Plex's documented naming rules to the letter, so a file can fail here and still work fine in Plex. The checks may also contain mistakes. [See what it checks.](#-what-shelfscan-checks)

## 📚 Overview

ShelfScan scans a folder, either local or on a network, and reports each file or folder whose name breaks Plex's naming conventions. It covers file names, folder structure and multi-episode names for movies and TV shows. Music is not supported.

**⚠️ ShelfScan never modifies or renames anything.** It only reads and reports.

## 🧰 Features

* 💻 Runs on Windows 10 and 11, Linux (x64, ARM64, ARM32) and macOS (Intel and Apple Silicon).
* 📂 Scans local and network folders for movies and TV shows.
* 🛡️ Read-only: your files are never changed.
* 📝 Lists every problem found with each file, not just the first one.
* 🔍 Checks multi-episode names, split parts, editions, IDs, season folders and show folders.
* 🎯 Detects whether a library holds movies or TV shows, or you can set the type yourself.
* 🔢 Returns an exit code, so scripts can tell a clean scan from one with problems.
* 🧪 Has a built-in self-test, backed by a folder of empty dummy movies and TV shows.

## 📦 Download

Get the latest version from https://github.com/mrsilver76/shelfscan/releases.

Each release includes the following files (`x.x.x` is the version number):

|Platform|Download|
|:--------|:-----------|
|Microsoft Windows 10 & 11|`ShelfScan-x.x.x-win-x64.exe` ✅ **Most users want this**|
|Linux (64-bit Intel/AMD), including Docker, e.g. Synology NAS|`ShelfScan-x.x.x-linux-x64`|
|Linux (64-bit ARM), e.g. Pi 4 and newer|`ShelfScan-x.x.x-linux-arm64`|
|Linux (32-bit ARM), e.g. Pi 3 and older|`ShelfScan-x.x.x-linux-arm`|
|macOS (Apple Silicon)|`ShelfScan-x.x.x-osx-arm64`|
|macOS (Intel)|`ShelfScan-x.x.x-osx-x64`|
|Other/Developers|Source code (zip / tar.gz)|

There is no installer. Download the file and run it from a terminal or command prompt. The examples below call it `ShelfScan`, so either rename the file or type its full name. Every platform needs the .NET 10.0 runtime. The sections below say how to get it.

### Windows users

- Download the Windows file (see the table above).
- Install the [.NET 10.0 runtime](https://dotnet.microsoft.com/en-us/download/dotnet/10.0/runtime) if you don't already have it.
- ⚠️ Do not install the SDK, ASP.NET Core Runtime or Desktop Runtime.

### macOS users

- Download the file for your platform (see the table above).
- Install the [.NET 10.0 runtime](https://dotnet.microsoft.com/en-us/download/dotnet/10.0/runtime). A more technical guide is [here](https://learn.microsoft.com/en-gb/dotnet/core/install/macos).
- ⚠️ Do not install the SDK, ASP.NET Core Runtime or Desktop Runtime.
- Make the file executable: `chmod +x ShelfScan-x.x.x-<your-platform>`
- If you get `zsh: killed` when you run it:
  - Apply an ad-hoc code signature: `codesign --force --deep --sign - ShelfScan-x.x.x-<your-platform>`
  - Remove the quarantine attribute: `xattr -d com.apple.quarantine ShelfScan-x.x.x-<your-platform>`

### Linux users

- Download the file for your platform (see the table above).
- Install the [.NET 10.0 runtime](https://dotnet.microsoft.com/en-us/download/dotnet/10.0/runtime). A more technical guide is [here](https://learn.microsoft.com/en-gb/dotnet/core/install/linux).
- ⚠️ Do not install the SDK, ASP.NET Core Runtime or Desktop Runtime.
- Make the file executable: `chmod +x ShelfScan-x.x.x-<your-platform>`

### Docker users

- Install the [.NET 10.0 Linux runtime](https://learn.microsoft.com/en-gb/dotnet/core/install/linux) inside the container, or start from a [.NET container image](https://learn.microsoft.com/en-gb/dotnet/core/docker/introduction#net-images).
- ⚠️ Do not install the SDK, ASP.NET Core Runtime or Desktop Runtime.
- Use the Linux build that matches the container's CPU (usually `linux-x64`).
- Mount your media folders into the container with read access.

### Platform testing notes

* Tested extensively: Windows 11
* Tested moderately: Linux (64-bit ARM, Raspberry Pi 5 only)
* Not tested: Windows 10, Linux (x64), Linux (32-bit ARM), Docker, macOS (Intel and Apple Silicon)

> [!NOTE]
> I have no experience with Docker or macOS, so I can't test them or give platform-specific advice. ShelfScan should work on both, but I can only help with questions about the tool itself.

## 🚀 Quick start guide

Scan a movie library and list the files that fail:

```
ShelfScan "D:\Media\Movies"
```

* ShelfScan will attempt to automatically detect whether the folder holds movies or TV shows.
* Only invalid files are listed.

Scan a TV library, set the type yourself and also list the files that pass:

```
ShelfScan "D:\Media\TV" -t tv -p
```

* Use `-t` whenever ShelfScan is unable to guess the correct type.
* `-p` adds a list of valid files after the invalid ones.

Save the report to a file:

```
ShelfScan "D:\Media\TV" -t tv > report.txt
```

> [!TIP]
> Give ShelfScan the same top-level folder that you set as the library location in Plex.

## 🔎 What ShelfScan checks

ShelfScan checks names against the rules on Plex's support pages for movies and TV shows. The pages it uses are listed in [Resources](#-resources).

Plex's documentation isn't always clear, so I've used what it says and what its examples show. If every example uses a particular format, ShelfScan treats that format as the rule unless Plex says otherwise. **A file that fails may still match and show up correctly in Plex.**

### Checks for movies

1. The `Movie Name (Year)` pattern for files and folders. The year is required.
2. `{imdb-tt...}` and `{tmdb-...}` IDs, and `{edition-...}` tags (32 characters at most).
3. Split-part names, each part in its own folder.

### Checks for TV shows

1. The show folder, the season folder (`Season X` or `Specials`) and the `SxxExx` episode number, including multi-episode names.
2. That the season in the folder matches the season in the file name.
3. Extras folders, split-part names and ID tags.

### Checks not performed

- Letter case is ignored.
- Text in `[..]` is ignored, except an ID or edition (`[tmdb-123]`), which Plex only reads in `{..}`.
- Subtitles and artwork are not scanned.
- Movie extras folders and `Versions` folders are not checked.
- Only video files are scanned (`.mkv`, `.mp4`, `.avi`, `.m4v`, `.mov`, `.wmv`, `.ts`, `.mpg`, `.mpeg`, `.flv` and `.iso`). Other files are ignored.
- `Plex Versions` folders, NAS and system folders (`@eaDir`, `#recycle`, `$RECYCLE.BIN`, `System Volume Information`, `lost+found` and `.Trash-*`) and symbolic links are skipped.
- IDs are not looked up in TMDB, TVDB or IMDb. Only their format is checked.

## 💻 Command line options

ShelfScan is a command line tool. Run it from a terminal or command prompt and give every option and argument on the command line.

```
ShelfScan <folder> [options]
```

To save the output, append `> [filename]` to the command line.

### Mandatory arguments

- **`<folder>`**  
  The folder that holds your media. Use the same top-level folder that you configured in Plex.

### Optional arguments

- **`-t <type>`**, **`--type <type>`**  
  Sets the content type to `movie` or `tv`. Without it, ShelfScan guesses `tv` (if any path contains `SxxExx`), otherwise `movie`. If the guess is wrong, use this option to override.

- **`-p`**, **`--pass`**  
  Lists the files that pass as well. They are hidden by default.

- **`-s`**, **`--selftest`**  
  Runs the self-test. `<folder>` must be a folder with `pass` and `fail` sub-folders, each holding `movies` and `tv` sub-folders. Every file under `pass` must be valid and every file under `fail` must be invalid, and the report shows which behaved as expected. The `test` folder in this repo is set up this way. It's recommended that your own test content is not based on any real TV or movie names and each file is 0 bytes in size.

- **`-h`**, **`--help`**  
  Shows the command line options.

### Exit codes

ShelfScan exits with a code that indicates the result of the scan. This can be used by scripts and scheduled tasks if required.

| Code | Meaning |
|---|---|
| `0` | The scan completed and every file passed. Also used when no media files are found, and for `--help`. |
| `1` | The scan completed and found invalid files. For `--selftest`, at least one file did not behave as expected. |
| `2` | ShelfScan could not do the job: a usage error (unknown option, missing or extra folder, folder does not exist, bad `-t` type), a missing self-test folder or an unexpected error. |

## 🛟 Questions/problems?

Please raise an issue at https://github.com/mrsilver76/shelfscan/issues.

## 💡 Future development: open but unlikely

I don't plan to add anything more to ShelfScan. The topic is dull, it isn't holding my interest, and my own library is already named correctly, so I have nothing left to check.

There's also a limit to what it can do. ShelfScan finds badly named files but doesn't fix them, and I have no plans to add that. There are [plenty of existing tools that can rename media to Plex's format](https://www.google.com/search?q=program+rename+files+to+plex+format), and one of those will serve you better than a checker that only does half the job.

New features are highly unlikely. If a serious bug turns up in the checks, I'm more likely to fix it, and you can report one by choosing "Plex naming validation issue" when you [open a new issue](https://github.com/mrsilver76/shelfscan/issues/new/choose).

I'll keep the rules in step with Plex for a while, but not forever. Plex doesn't change them often, so ShelfScan should stay accurate for some time after I stop, but eventually its rules will become out of date.

You're welcome to fork it. The code is GPL v2 or later.

## 📝 Attribution

- Bookshelf icons created by smalllikeart - Flaticon (https://www.flaticon.com/free-icons/bookshelf)
- Plex is a registered trademark of Plex, Inc. This tool is not affiliated with or endorsed by Plex, Inc.

## 🌍 Resources

These Plex pages explain how to name and organise your content. They are also where ShelfScan gets its rules:

- [Naming and organizing your movie media files](https://support.plex.tv/articles/naming-and-organizing-your-movie-media-files/)
- [Naming and organizing your TV show files](https://support.plex.tv/articles/naming-and-organizing-your-tv-show-files/)
- [Multiple editions](https://support.plex.tv/articles/multiple-editions/)
- [Local files for TV show trailers and extras](https://support.plex.tv/articles/local-files-for-tv-show-trailers-and-extras/)
- [Local media assets for movies](https://support.plex.tv/articles/200220677-local-media-assets-movies/)
- [Using subtitles](https://support.plex.tv/articles/categories/your-media/using-subtitles/)

## 🕰️ Version history

See [CHANGELOG.md](CHANGELOG.md).
