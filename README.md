[![License](https://img.shields.io/github/license/SkyCD/SkyCD.Plugin.FileFormat.Basenji?style=flat-square)](LICENSE)
[![Latest release](https://img.shields.io/github/v/release/SkyCD/SkyCD.Plugin.FileFormat.Basenji?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.Basenji/releases)
[![Build status](https://img.shields.io/github/actions/workflow/status/SkyCD/SkyCD.Plugin.FileFormat.Basenji/nuget.yml?branch=main&style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.Basenji/actions/workflows/nuget.yml?branch=main)
[![Downloads](https://img.shields.io/github/downloads/SkyCD/SkyCD.Plugin.FileFormat.Basenji/total?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.Basenji/releases)
[![SkyCD v3.0+](https://img.shields.io/badge/SkyCD-v3.0%2B-blue?style=flat-square)](https://github.com/SkyCD/SkyCD/releases)

# Basenji Fileformats (readonly)

This plugin lets SkyCD open catalogs made by [Basenji](https://github.com/pulb/basenji), a free
open source program for [Windows](https://www.microsoft.com/en-us/windows) and Linux that indexes
media collections, so a disc or a USB stick can be browsed and searched without attaching it. With
this plugin installed, Basenji catalog files (`.vdb`) appear in SkyCD as an ordinary catalog: you can
browse the recorded discs and the folders and files on them, and see the details Basenji stored,
such as sizes, dates, tags and checksums. Opening is read-only: SkyCD never changes the original
file and cannot save this catalog format back.

## Installation

### From the SkyCD marketplace (recommended)

1. Open SkyCD and go to **Options → Plugins**.
2. Search for "Basenji Fileformats (readonly)" in the marketplace and choose **Install**.
3. SkyCD activates the plugin; restart is not required.

### Manual installation

1. Download the latest `SkyCD.Plugin.FileFormat.Basenji.<version>.nupkg` from the
   [releases page](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.Basenji/releases).
2. A `.nupkg` file is a ZIP archive: extract it and copy the files from `lib/net10.0/` into a new
   folder under your SkyCD plugin folder (set under **Options → Plugins → Plugin folder**). That
   folder holds the plugin assembly, its `.deps.json`, the SQLite reader library
   `Microsoft.Data.Sqlite.dll`, the three `SQLitePCLRaw.*.dll` files it needs, and the `runtimes/`
   subfolder with the native SQLite library for each platform. The package carries no copy of the
   SkyCD SDK assembly, because SkyCD provides that one itself.
3. In **Options → Plugins**, rescan the plugin folder if SkyCD does not pick the plugin up.

The same package is published to the SkyCD GitHub Packages feed, and the marketplace feed lists
every released version, so the marketplace route is the simplest one.

## Opening a catalog

Choose **File → Open…** (`Ctrl+O`), set the file type list to **Basenji Catalog (\*.vdb)**, and pick
a catalog file, for example `MyCollection.vdb`. SkyCD loads it as a catalog. The plugin adds no
settings page and no window of its own.

## What this plugin supports

Imported from each Basenji catalog:

- **Discs and collections**: each Basenji volume becomes a top level entry named after its title, for
  example `Backup CD 1`. A volume without a title is named `Volume <id>`.
- **Folders and files** recorded on those volumes, with the folder tree and the sizes Basenji stored.
  A file entry also carries the path of the file inside its volume, and an item without a name is
  shown as `Item <id>`.
- **Disc details** on Properties (`Alt+Enter`): `media_type` saying `AudioCd` or `FileSystem`,
  `drive_type` as `CDRom`, `Fixed`, `Network`, `Removable` or `Unknown`, `IsHashed` as `true` or
  `false`, the recorded `FilesCount` and `DirsCount`, and `ArchiveNr`, `Category`, `description`,
  `skycd.tags` and `date_added` when Basenji filled them in. A disc that was lent out also carries
  `LoanedTo`, exposed as `Borrow` and `Loan` too, with `LoanedDate` and `ReturnDate`. An audio CD
  adds `duration`.
- **File details**: `mimetype`, `last_write_time`, `comment`, `skycd.tags`, `ItemId` and `VolumeId`,
  plus the checksum Basenji recorded, carried in both `Hash` and `Checksum`. An audio track carries
  `duration` instead of a byte size.
- **Stored metadata** on an item, such as audio tags and document properties, mapped to named
  properties including `Artist`, `Album`, `Title`, `Year`, `Genre` and `Publisher`. Basenji sometimes
  holds more than one value for the same field; the plugin joins them with a semicolon and a space.

Not supported:

- **Saving back**: SkyCD cannot write or export this format; the original file is never changed.
- **Newer catalogs**: only Basenji catalog versions up to 4 import. A higher version number reports
  an error.
- **Catalogs with no volumes**: importing one reports an error and imports nothing.
- **Files that are not Basenji catalogs**: an empty file, a truncated file, or a `.vdb` file that is
  not a Basenji catalog reports an error and imports nothing.
- **Checksum verification**: the checksum text is what Basenji stored. SkyCD neither computes nor
  compares hashes, so a checksum only tells you what Basenji recorded.

## License

[MIT](LICENSE). Bundled dependencies retain their own licenses:

- [SQLitePCLRaw.lib.e_sqlite3](third-party-licenses/SQLitePCLRaw.lib.e_sqlite3) (Apache-2.0)

## Contributing

- Report bugs and request features through [GitHub Issues](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.Basenji/issues).
- To fix a bug or add a feature, fork the repository and open a pull request against `main`.
- Development setup: the current .NET SDK, at the version pinned in `global.json`. The plugin and
  its tests build from the published `SkyCD.SDK` and `SkyCD.Testing` packages, so no SkyCD checkout
  is needed. Restore needs access to the SkyCD GitHub Packages feed configured in `NuGet.Config`.
- Build and test. The repository has no solution file, so build the projects directly:

      dotnet build src/SkyCD.Plugin.FileFormat.Basenji/SkyCD.Plugin.FileFormat.Basenji.csproj -c Release
      dotnet test tests/SkyCD.Plugin.FileFormat.Basenji.Tests/SkyCD.Plugin.FileFormat.Basenji.Tests.csproj -c Release

  The tests write their own synthetic `.vdb` files, so running them needs no Basenji installation.