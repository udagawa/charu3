# Build and test

## Requirements

- .NET 10 SDK
- Windows 10/11 (to build and run the app). Core and the tests can also be built on Linux/WSL
- (Docs) Python 3.12 + `pip install -r docs-requirements.txt`

## Build

```powershell
# Windows
.\build.ps1 [Debug|Release]
```

```bash
# Use the Windows-side dotnet.exe from WSL (keeping the UNC path)
./build-from-wsl.sh [Debug|Release]
```

Output: `dist\Charu4.exe` (a single-file exe, published to `src/Charu4.App/bin/Windows_NT/x64/<Configuration>/net10.0-windows10.0.19041.0/win-x64/publish/`)

`Directory.Build.props` separates `bin/` `obj/` per OS (`Unix` / `Windows_NT`),
so building the same source tree alternately from WSL and Windows does not interfere.

### Distribution

`Charu4.exe` alone is enough to run it (single-file publish, configured in `Charu4.App.csproj`). .NET is framework-dependent, so the .NET 10 Desktop Runtime is required.

- Icons and `rep.dic` are embedded resources (`AppIcons` / `RepDicPlugin.BundledDictionary`)
- Native DLLs such as `duckdb.dll` are inside the exe too and are extracted to `%TEMP%\.net\Charu4\` on first run
- In a single file, assemblies have no file (`Assembly.Location` is empty), so the references for compiling C# macros are built from the loaded metadata (`CSharpMacroRunner.ReferenceOf`). Do not add code that relies on `Location` or on files placed next to the exe

## Tests

```bash
dotnet test tests/Charu4.Core.Tests
```

| Test | Covers |
|---|---|
| `DataTreeTests` / `TreeOperationTests` | Tree operations, history folders, moves |
| `DuckDbDataStoreTests` | DuckDB save/load round trip, diff save, export, images, old schema upgrade |
| `C3dReaderTests` | `.c3d` 1.0/1.1 × time_t 4/8 bytes (`C3dReader` in the migration tool) |
| `MigrateLegacyTests` | Migration tool: `$WR` conversion and warnings for removed features (`$WH`, plug-ins now `.csx` samples, removed `convText` types and extended macros) |
| `DataImporterTests` | Migration and merge |
| `SettingsTests` / `SettingsCloneTests` | Settings defaults, `Charu4.toml` round trip (UTF-8), relative data path, per-app keys, `Clone()`, comments kept on save, no overwrite on syntax errors, multi-line templates; `Charu3.ini` is not read by the app; cp932 `Charu3.ini` converted by the migration tool, with warnings for removed settings |
| `MacroEngineTests` | Date macros, escaping, `$SHELL`/`$RELATE`, key macro splitting, hotkey parsing |
| `CSharpMacroTests` | C# macro execution, compile errors, timeout |
| `PluginDispatchTests` | Resolving `$PLUG-IN<>` (DLL names, `.csx`, unknown plug-ins) |
| `MacroPluginTests` | Built-in plug-ins (ports of the old DLLs), removed `convText` types |
| `FormatPluginTests` | Other tools' formats in the migration tool (Charu2 / CLCL / HotClip / QTClip / Quui / ToClip) |
| `SamplePluginTests` | Sample `.csx` files in `samples/plugins` (including `countText` / `addBR` / `addQuotation` / `seline`, which replace former built-ins) |
| `ActiveContentScannerTests` | Detecting executable macros confirmed on import |
| `TranslateSettingsTests` / `TranslationSessionTests` / `ClaudeTranslatorTests` | Translation settings (default languages, key assignment and warnings), target history, cache, long text, failures and cancel, calling `claude` (a fake one, no network) |
| `FuzzyFilterTests` | Popup filter (fuzzy matching) |
| `DataOptionValidatorTests` | Extended macro validation (including warnings for removed keys) |

### App (Win32 Interop) tests

`tests/Charu4.App.Tests` is Windows-only. It does not reference the app (exe); it links the sources in `src/Charu4.App/Interop`.
It uses a real Win32 EDIT control, the clipboard and hotkeys.

```powershell
dotnet test tests/Charu4.App.Tests                      # only tests that do not send keys
$env:CHARU4_UI_TESTS = "1"; dotnet test tests/Charu4.App.Tests   # also tests that send keys / change focus
```

| Test | Target |
|---|---|
| `ClipboardTests` | Text read/write, history-exclusion format, saving/restoring all formats, images, change notification (`WM_CLIPBOARDUPDATE`) |
| `ImageCodecTests` | Image history conversion (CF_DIB ⇔ PNG) |
| `PasteTests` | Pasting (message / Ctrl+V), key macros, `$SEL` (copy key / UI Automation) |
| `HotKeyTests` | Hotkey registration, conflicts, notification when pressed |

- The clipboard is shared by the whole OS, so these tests run serially and save/restore your clipboard around the run
- When the clipboard is unavailable (e.g. the PC is locked), those tests are skipped
- Tests that send keys run only with `CHARU4_UI_TESTS=1`, so they never drive your desktop unexpectedly.
  GitHub Actions (`.github/workflows/charu4-test.yml`) runs them all on windows-latest and fails instead of skipping

### End-to-end UI tests

`tests/Charu4.UiTests` drives the built `Charu4.exe` from outside with UI Automation ([FlaUI](https://github.com/FlaUI/FlaUI)).
It copies the exe to a temporary folder and starts it in portable mode (your `%APPDATA%\Charu4` is never touched), opens the popup with
dedicated hotkeys (such as `Ctrl+Alt+Shift+F23`), and pastes into a target window (a WinForms text box) created inside the test process.

```powershell
.\build.ps1                                                # build the app first, with the same configuration
$env:CHARU4_UI_TESTS = "1"; dotnet test tests/Charu4.UiTests  # about 5 minutes; do not use the PC while it runs
```

- They really send keys and take the focus, so they run only with `CHARU4_UI_TESTS=1`. They are not run in CI (local only)
- They fail while Charu4 is running (single-instance check). Exit it first
- Set `CHARU4_EXE` to test another exe (e.g. a Release build)
- See each test's comments and section 1.5 of `charu4/MANUAL-TEST.md` for the covered cases.
  The tray icon, visuals, IME and pasting into real apps (Notepad, Word, browser, terminal) are still checked by hand

## Documentation

```bash
pip install -r docs-requirements.txt
mkdocs serve          # preview at http://127.0.0.1:8000
mkdocs build --strict
```

- `docs/ja/` is Japanese (default) and `docs/en/` is English. Keep file names and navigation identical in both languages
- Pushing to the `main`/`master`/`charu4` branch deploys to GitHub Pages via `.github/workflows/charu4-docs.yml`
  (set repository Settings → Pages → Source to **GitHub Actions**)

## Security checks (GitHub Actions)

Pushing or opening a PR that changes `charu4/` runs `.github/workflows/charu4-security.yml` (it also runs weekly).

| Job | What | Result |
|---|---|---|
| `codeql` | CodeQL static analysis of C# (`security-extended`). The WPF app cannot be built on Linux, so it analyzes without building | Security → Code scanning |
| `dependencies` | NuGetAudit during `dotnet restore` (NuGet, including transitive) and `pip-audit` (docs Python packages) check known vulnerabilities | Fails on low or higher |
| `secrets` | gitleaks detects passwords, tokens, etc. written in files | Fails if found |

To check packages locally:

```bash
dotnet restore Charu4.slnx -p:EnableWindowsTargeting=true -p:NuGetAuditMode=all -p:NuGetAuditLevel=low
```

## Coding conventions

- **Do not omit** `{}` for `if` / `else` / `for` / `foreach` / `while` / `using`. `csharp_prefer_braces = true:error` in `.editorconfig` together with `EnforceCodeStyleInBuild` makes this a build error. To fix in bulk:
  `dotnet format style <project> --diagnostics IDE0011 --severity error`
- Source, data, and settings are all UTF-8 (no BOM) with LF line endings
- Keep Windows-dependent code out of Core (so it stays testable on Linux). Delegate external operations to App through interfaces (`IMacroHost`, `IScriptActions`)
- For code ported from Charu3, leave the original function name in a comment as `/// (旧 xxx)` (i.e. "formerly xxx in Charu3")

## Adding a new macro

1. Add a replacement to `MacroEngine.ExpandBody` (text macros), or add a property/method to `ScriptGlobals` (C# macros)
2. If needed, add icon detection to `DataTree.DecideIcon`
3. Add a template to `DefaultTemplates.Macro`
4. Add tests to `MacroEngineTests` / `CSharpMacroTests`
5. Update the manual (`docs/ja/macros.md`, `docs/en/macros.md`)

## Adding a built-in plug-in

Plug-ins bundled with the app are classes implementing `IMacroPlugin`. Users can do most things with `.csx`
([Writing plug-ins](../plugins.md)), so only make widely useful plug-ins built-in.

1. Create `src/Charu4.Core/Plugins/Macro/<Name>Plugin.cs`. If it is `public sealed` with a parameterless constructor,
   `PluginRegistry` registers it automatically via reflection (no list to update)

    ```csharp
    namespace Charu4.Core.Plugins.Macro;

    /// <summary>Reverses the order of lines.</summary>
    public sealed class ReverseLinesPlugin : IMacroPlugin
    {
        public string Name => "Reverse lines";

        // DLL names for $PLUG-IN<reverseLines,...> (case-insensitive). List old DLL aliases too
        public IReadOnlyList<string> DllNames { get; } = new[] { "reverseLines" };

        // Shown as the tooltip of the template in the edit dialog
        public string Description => "Reverses the lines of the text. Example: $PLUG-IN<reverseLines,$SEL>$PLUG-IN";

        public string Invoke(string argument, PluginContext context)
        {
            var lines = argument.Replace("\r\n", "\n").Split('\n');
            Array.Reverse(lines);
            return string.Join("\r\n", lines);
        }
    }
    ```

2. What `PluginContext` offers
    - `Selection` `Clipboard` `WindowTitle` `Item` — run-time information
    - `FindFile(path)` — finds dictionaries etc. in the settings folder → `%APPDATA%\Charu4` → the exe folder (each directly, then `plugin\`, then `plugins\`)
    - `Host.InputBox` / `Host.SendMessageToTarget` / `Host.Warn` — UI and Win32 operations. Core must not depend on Windows, so always go through `IPluginHost`
3. Report errors with `Host.Warn` and return `""` (the paste continues). Throwing removes just that plug-in tag with a warning
4. Embed bundled files (UTF-8) in Core as embedded resources (e.g. `rep.dic` → `Plugins/Macro/Assets/rep.dic`, `RepDicPlugin.BundledDictionary`). The exe is a single file, so do not place files next to it
5. Add tests to `tests/Charu4.Core.Tests/MacroPluginTests.cs` (a fake `IPluginHost` is provided)
6. Add it to the [plug-in list](../macros.md#plug-ins) in the manual (Japanese and English)

### Samples and tools

| Path | Description |
|---|---|
| `samples/plugins/*.csx` | Sample user `.csx` plug-ins, verified by `SamplePluginTests` |
| `samples/Charu4.PluginRunner` | CLI (`charu4-plugin-run`) that runs/checks a `.csx` without the app by calling `CSharpMacroRunner.RunFile` directly |

## Adding a new extended macro

1. Add a constant to `DataOptions`
2. At the usage site, use `DataTree.GetInheritedOption(item, key)` (inherited from parents) or `DataOptions.GetInt(item.Macro, key)`
3. Add a template to `DefaultTemplates.DataMacro` (`name@target@Key=`, target is D/F/R/A)
4. Register the value type and whether it is history-folder only in `DataOptionValidator.Keys` (otherwise the edit dialog warns about an unknown key)
