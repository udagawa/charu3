# Migrating from Charu3

Charu3 data (`.c3d`) and settings (`Charu3.ini`) can be imported as-is. The original files are not modified.

## Settings

When Charu4 starts without its own settings (`Charu4.ini`) and `Charu3.ini` is in the same folder as `Charu4.exe`,
its contents are loaded as initial values (Shift_JIS ini files are detected automatically and re-saved as UTF-8).

The easiest way is to put `Charu4.exe` in the folder containing `Charu3.ini` and run it.

## Data

### Automatic (first launch)

When Charu4 starts without a data file (`Charu4.duckdb`), it offers to migrate if a `.c3d` exists in one of these locations:

1. The file specified by `DataFile` in `Charu3.ini`
2. `\<user name>\Charu3.c3d` in the `Charu4.exe` folder
3. `\Charu3.c3d` in the `Charu4.exe` folder

### Manual

- Tray menu **Import Charu3 data (.c3d)** — Add to the root of the current data
- Popup context menu **Item → Import** — Create an "Import" folder at the selected position and add to it
- Choose a `.c3d` with **Switch data file** in the tray menu — Convert to a `.duckdb` with the same name and switch to it

### Command line (charu4-migrate.exe)

The migration tool is a separate exe from the app (`Charu4.exe`). It is rarely needed, so it is not bundled with the app.
Build it with `dotnet build src/Charu4.Migrate -c Release` to get `src/Charu4.Migrate/bin/<OS>/Release/net10.0/charu4-migrate.exe`
(or run it with `dotnet run --project src/Charu4.Migrate -- <args>`).

```
charu4-migrate <Charu3.c3d> [output.duckdb] [--merge] [--force] [--format NAME]
```

| Option | Description |
|---|---|
| output.duckdb | Defaults to `Charu4.duckdb` in the same folder as the input |
| `--merge` | Keep the existing DB and add to its root |
| `--force`, `-y` | Overwrite the existing DB without confirmation |
| `--format NAME` | Input format of another tool (`Charu2` `CLCL` `hotclip` `QTClip` `Quui` `ToClip`). Detected from the extension if omitted |

### Data from other tools (migration tool only)

The formats handled by Charu3's data-compatibility plug-ins (`RW_*.dll`) can be converted to DuckDB with `charu4-migrate`
(they are not built into the app). Files are read as Shift_JIS (cp932).

```
charu4-migrate <file> [output.duckdb] --format <name>
```

| `--format` | File | Notes |
|---|---|---|
| `Charu2` | `*.dat` / `*.cdt` | |
| `CLCL` | `history.dat` / `regist.dat` | Give either one; both in the same folder are read |
| `hotclip` | Phrase `*.txt` | `HotClip.hch` in the same folder is read as a history folder |
| `QTClip` | `*.txt` | |
| `Quui` | `*.qui` | Split into folders of 20 items |
| `ToClip` | `*.dat` | Reads `clphistry.dat` / `tctitle.dat` / `tctext.dat` in the same folder |

Without `--format` the format is detected from the extension (for `.dat` / `.txt`, the first format that reads the file wins).
HotClip / QTClip date macros (`\Y` etc.) are not converted; rewrite them with Charu macros such as `$Y` if needed.

## Compatibility

| Charu3 | Charu4 |
|---|---|
| `Charu3Data1.0` (Shift_JIS version) / `Charu3Data1.1` (Unicode version) | Supported |
| One-time items | Not migrated (not saved by Charu3 either) |
| Extended macros (`Count=` `HotKey=` etc.) | Work as-is |
| `<charuMACRO>` `<charuMACRO_KEY>` | Work as-is (Reiwa `$WR` added) |
| `$PLUG-IN<...>` (DLL plug-ins) | The bundled plug-ins work as-is via C# ports ([list](macros.md#plug-ins)). Replace your own DLLs with `plugins\<name>.csx` ([C# macros](csharp-macros.md#c-plug-ins-csx)) |
| `URLencode` plug-in | The default encoding is now UTF-8. Add `charset=shift_jis,` if you need Shift_JIS |
| Data-compatible plug-ins (CLCL, QTClip, etc.) | [Convert with the migration tool](#data-from-other-tools-migration-tool-only) |
| Icon skins (BMP) / translucency | Not supported |
