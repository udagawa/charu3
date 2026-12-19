# Migrating from Charu3

Charu3 data (`.c3d`) and settings (`Charu3.ini`) are converted with the separate migration tool `charu4-migrate.exe`.
The app (`Charu4.exe`) itself does not read them: it does not load `Charu3.ini` on first start, does not offer to migrate `.c3d` data,
and its import / switch data file dialogs accept only `.duckdb`. The original files are not modified.

## Getting the migration tool

The migration tool is a separate exe from the app. It is rarely needed, so it is not bundled with the app.
Build it with `dotnet build src/Charu4.Migrate -c Release` to get `src/Charu4.Migrate/bin/<OS>/Release/net10.0/charu4-migrate.exe`
(or run it with `dotnet run --project src/Charu4.Migrate -- <args>`).

Steps:

1. Convert the settings with `charu4-migrate --ini Charu3.ini`
2. Convert the data with `charu4-migrate Charu3.c3d`
3. Put the resulting `Charu4.toml` and `Charu4.duckdb` next to `Charu4.exe` (portable mode) or in `%APPDATA%\Charu4\`

## Settings

```
charu4-migrate --ini <Charu3.ini> [Charu4.toml] [--force]
```

Converts `Charu3.ini` (Shift_JIS / cp932) to `Charu4.toml` (UTF-8). The output defaults to `Charu4.toml` in the same folder as the input;
`--force` (`-y`) overwrites it without confirmation. Using the same file as input and output is an error.
A log file name (`LogfileName`) of `charu3.log` (the Charu3 default) becomes `charu4.log` (the Charu4 default).
See the [settings list](settings-list.md) for how each item maps and which defaults differ.

- `Charu4.toml` is TOML ([editing the settings file directly](settings.md#editing-the-settings-file-directly)). Charu4 reads only `Charu4.toml`, never `Charu3.ini`
- If `DataFile` (in Charu3.ini) points to anything other than a `.duckdb` (e.g. a `.c3d`), it is set to `Charu4.duckdb` in the folder of `Charu4.toml`, and a hint to convert the data is printed
- Put `Charu4.toml` next to `Charu4.exe` (portable mode) or in `%APPDATA%\Charu4\` ([where settings are stored](getting-started.md#where-settings-and-data-are-stored))

## Data

```
charu4-migrate <Charu3.c3d> [Charu4.duckdb] [--merge] [--force] [--format NAME]
```

| Option | Description |
|---|---|
| Charu4.duckdb | Output. Defaults to `Charu4.duckdb` in the same folder as the input |
| `--merge` | Keep the existing DB and add to its root |
| `--force`, `-y` | Overwrite the existing DB without confirmation |
| `--format NAME` | Input format of another tool (`Charu2` `CLCL` `hotclip` `QTClip` `Quui` `ToClip`). Detected from the extension if omitted |

The input can also be a `.duckdb` (its items are checked and converted in the same way). Using the same file as input and output is an error (give an output file name).
When converting, `$WR` is replaced with `$WY`, and `令和$WR` with `$WG$WY`.

Charu4 itself only accepts `.duckdb`. To add Charu3 data to your existing data, use `--merge`, or import the converted `.duckdb`
with right-click → **Item → Import** in the popup.

## Warnings for removed features

Some Charu3 features have been removed in Charu4. Both commands print a list of the places that use them:

```
警告 (n 件): Charu4 で削った機能を使っています
  - ...
```

| Checked | Handling |
|---|---|
| Removed settings whose value differs from Charu4's fixed behavior (double-press hotkeys, corner popup, caret offset, IME off, folder expand options, quick access, stock mode options, sounds, Word workaround (not needed: replaced by reading the clipboard after its owner responds), tooltip mode, translucency, icon skins) | Warning ([current settings](settings.md)) |
| Key send method "Charu2Pro compatible" | Changed to normal key sending, with a warning |
| `DataFile` not a `.duckdb` (settings) | Set to `Charu4.duckdb`, with a hint to convert the data |
| `$WR` (Reiwa year) | Converted: `令和$WR` → `$WG$WY`, other `$WR` → `$WY` |
| `$WH` (Heisei year) | Warning. Rewrite with `$WG$WY` etc. |
| Plug-ins that are not built in (every `$PLUG-IN` other than the built-in `input` `repDic` `convText` `URLencode` `postMsg`) | Warning. For `countText` `addBR` `addQuotation` `seline` / `sline`, copy the sample `.csx` ([list](macros.md#plug-ins)); for others, put your own `.csx` in the `plugins` folder |
| Removed `convText` types | Warning ([kept types](macros.md#plug-ins)) |
| Removed extended macros (`Number=` `TitleLen=` `ClassHistory=` `DuplicationCheck=`, `HotKey=alt*2` etc.) | Warning |

## Data from other tools (migration tool only)

The formats handled by Charu3's data-compatibility plug-ins (`RW_*.dll`) can be converted to DuckDB with `charu4-migrate`
(they are not built into the app). Files are read as Shift_JIS (cp932).

```
charu4-migrate <file> [output.duckdb] --format <name>
```

| `--format` | File | Notes |
|---|---|---|
| `Charu2` | `*.dat` / `*.cdt` | |
| `CLCL` | `history.dat` / `regist.dat` | Give either one; both in the same folder are read. `history.dat` becomes a history folder (`Count=200`) |
| `hotclip` | Phrase `*.txt` | `HotClip.hch` in the same folder is read as a history folder |
| `QTClip` | `*.txt` | |
| `Quui` | `*.qui` | Split into folders of 20 items |
| `ToClip` | `*.dat` | Reads `clphistry.dat` / `tctitle.dat` / `tctext.dat` in the same folder |

Without `--format` the format is detected from the extension (`.cdt` is Charu2; for `.dat` / `.txt`, the first format that reads the file wins).
HotClip / QTClip date macros (`\Y` etc.) are not converted; rewrite them with Charu macros such as `$Y` if needed.

## Compatibility

| Charu3 | Charu4 |
|---|---|
| `Charu3Data1.0` (Shift_JIS version) / `Charu3Data1.1` (Unicode version) | Supported |
| One-time items | Not migrated (not saved by Charu3 either) |
| Extended macros (`Count=` `HotKey=` etc.) | Work as-is, except the [removed ones](#warnings-for-removed-features) |
| `<charuMACRO>` `<charuMACRO_KEY>` | Work as-is (the migration tool converts `$WR` to `$WY`; `$WH` has been removed and is warned about) |
| `$PLUG-IN<...>` (DLL plug-ins) | `input` `repDic` `convText` `URLencode` `postMsg` work as-is via C# ports; `countText` `addBR` `addQuotation` `seline` work by copying the sample `.csx` ([list](macros.md#plug-ins)). Replace your own DLLs with `plugins\<name>.csx` ([C# macros](csharp-macros.md#c-plug-ins-csx)) |
| `URLencode` plug-in | The default encoding is now UTF-8. Add `charset=shift_jis,` if you need Shift_JIS |
| Data-compatible plug-ins (CLCL, QTClip, etc.) | [Convert with the migration tool](#data-from-other-tools-migration-tool-only) |
| Icon skins (BMP) / translucency / sounds / search dialog / quick access | Not supported |
