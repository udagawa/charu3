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

### Command line

```
charu4-migrate <Charu3.c3d> [output.duckdb] [--merge] [--force]
```

| Option | Description |
|---|---|
| output.duckdb | Defaults to `Charu4.duckdb` in the same folder as the input |
| `--merge` | Keep the existing DB and add to its root |
| `--force`, `-y` | Overwrite the existing DB without confirmation |

## Compatibility

| Charu3 | Charu4 |
|---|---|
| `Charu3Data1.0` (Shift_JIS version) / `Charu3Data1.1` (Unicode version) | Supported |
| One-time items | Not migrated (not saved by Charu3 either) |
| Extended macros (`Count=` `HotKey=` etc.) | Work as-is |
| `<charuMACRO>` `<charuMACRO_KEY>` | Work as-is (Reiwa `$WR` added) |
| `$PLUG-IN<...>` (DLL plug-ins) | Not supported. Ignored with a notification at run time. Replace with [C# macros](csharp-macros.md) |
| Data-compatible plug-ins (CLCL, QTClip, etc.) | Not supported |
| Icon skins (BMP) / translucency | Not supported |
