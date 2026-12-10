# Writing plug-ins

Charu4 plug-ins are C# script files (`.csx`). No DLL build is needed: drop the file in place and call it with
`$PLUG-IN<name,argument>$PLUG-IN`.

!!! note
    Write `$PLUG-IN<...>$PLUG-IN` inside `<charuMACRO>` … `</charuMACRO>`. Outside it, it is pasted as plain text.
    Some call examples on this page omit the surrounding `<charuMACRO>`.

## A minimal plug-in

1. Create a `plugins` folder in the settings folder (tray menu **Open settings folder**)
2. Create `plugins\hello.csx` in UTF-8

    ```csharp
    "Hello, " + Arg + "!"
    ```

3. Put this in an item and paste it

    ```
    <charuMACRO>$PLUG-IN<hello,Alice>$PLUG-IN</charuMACRO>
    ```

    → `Hello, Alice!`

The last expression (or the value you `return`) is pasted. The file is re-read on every run, so you can edit and try
immediately (the compiled code is reused while the content is unchanged).

## How it is called

```
$PLUG-IN<name,argument>$PLUG-IN
         ~~~~ ~~~~~~~~
          │    └─ goes into Arg (everything after the first comma)
          └─ looks for plugins\name.csx
```

- It runs inside `<charuMACRO>` **after** date macros, `$SEL` and `$CLIP` are replaced,
  so you can pass the selection as in `<charuMACRO>$PLUG-IN<hello,$SEL>$PLUG-IN</charuMACRO>`
- `<charuMACRO>` `<charuCS>` `<charuMACRO_KEY>` `$SHELL<...>` etc. in the result are not treated as macros; they are pasted as plain text
- Names are case-insensitive. A path or `.dll` such as `$PLUG-IN<.\plugin\hello.dll,...>` is treated as `hello`
  (handy for replacing your own Charu3 DLL plug-ins)
- A `.csx` takes priority over a [built-in plug-in](macros.md#plug-ins) of the same name

### Where `.csx` files are looked up

1. `plugins\` in the settings folder (where `Charu4.toml` is)
2. `%APPDATA%\Charu4\plugins\`
3. `plugins\` in the `Charu4.exe` folder

Only these `plugins\` folders are used.

## Available variables and functions

| Name | Type | Description |
|---|---|---|
| `Arg` | string | The argument (the "argument" of `$PLUG-IN<name,argument>`) |
| `ScriptDir` | string | Folder containing this `.csx`. Put dictionaries and other files here |
| `Sel` | string | Text selected in the target (only fetched when the item contains `$SEL`) |
| `Clip` | string | Clipboard before running |
| `Title` / `Data` | string | Title / body (before expansion) of the running item |
| `WindowTitle` | string | Title of the target window |
| `Now` | DateTime | Run time (use `Now` rather than `DateTime.Now` so tests can fix it) |
| `Cancel` | CancellationToken | Cancelled on Esc or timeout. Pass it when waiting for external processes or network |
| `Keys.Send("keys")` | | Send keys ([key macro](macros.md#key-macros) syntax) |
| `Shell("command")` / `Open("URL")` | | Start a program / open with the associated app |

`System` `System.IO` `System.Linq` `System.Text` `System.Text.RegularExpressions` `System.Collections.Generic`
`System.Net.Http` `System.Globalization` `System.Threading.Tasks` are available without `using`.

!!! note "About Sel"
    `Sel` is only fetched for items whose body contains `$SEL` (getting the selection may require sending the copy key).
    To use the selection in a plug-in, pass it as an argument: `<charuMACRO>$PLUG-IN<name,$SEL>$PLUG-IN</charuMACRO>`.

## Common patterns

### Multiple arguments

`Arg` is everything after the first comma, so split it yourself. Limit the number of parts so the last argument (the text)
may contain commas.

```csharp
var a = Arg.Split(',', 3);       // before,after,text
return a[0] + a[2] + a[1];
```

### Reading files

Use `ScriptDir` as the base. Save files in UTF-8.

```csharp
var dic = File.ReadLines(Path.Combine(ScriptDir, "abbrev.tsv"))
    .Select(l => l.Split('\t', 2))
    .Where(p => p.Length == 2)
    .ToDictionary(p => p[0], p => p[1]);
```

### Returning multiple lines

Returning a string array (`IEnumerable<string>`) joins it with CRLF.

```csharp
return Sel.Split('\n').Select((l, i) => $"{i + 1}. {l.TrimEnd('\r')}").ToArray();
```

### Reporting errors

Throwing an exception shows the message as a tray notification and **cancels the paste**.

```csharp
if (a.Length < 3)
{
    throw new ArgumentException("surround: arguments are \"before,after,text\"");
}
```

To paste nothing, just `return "";`.

### Limitations

- Anything not finished within 5 seconds times out and the paste is cancelled. Press **Esc** to cancel while running.
  For slow work (AI, network, etc.), write `// charu4: timeout=seconds` at the top of the file to extend it up to 10 minutes.
  Then use `Cancel` so the work stops when cancelled
- It runs on a thread other than the UI thread; you cannot show windows
- It runs with Charu4's privileges. Check `.csx` files you receive from others before installing them

## Samples

Samples are in [`samples/plugins/`](https://github.com/udagawa/charu3/tree/charu4/charu4/samples/plugins) in the repository.
Copy them into your `plugins` folder to use them. Write the example calls inside `<charuMACRO>` … `</charuMACRO>`.
`countText` `addBR` `addQuotation` `seline` replace Charu3 plug-ins that are no longer built in; with the `.csx` in place,
existing calls such as `$PLUG-IN<.\plugin\countText.dll,$SEL>$PLUG-IN` work unchanged.

| File | Example | Description |
|---|---|---|
| `surround.csx` | `$PLUG-IN<surround,[,],$SEL>$PLUG-IN` | Surround text (multiple arguments) |
| `case.csx` | `$PLUG-IN<case,snake,$SEL>$PLUG-IN` | upper / lower / title / snake / camel / pascal |
| `abbrev.csx` + `abbrev.tsv` | `$PLUG-IN<abbrev,$SEL>$PLUG-IN` | Expand abbreviations from a dictionary file (`ScriptDir`) |
| `dateadd.csx` | `$PLUG-IN<dateadd,7,yyyy-MM-dd>$PLUG-IN` | Date n days later (`Now`) |
| `numbering.csx` | `$PLUG-IN<numbering,({0}) ,$SEL>$PLUG-IN` | Number each line of the selection (returns an array) |
| `claude.csx` | `$PLUG-IN<claude,Make this polite: $SEL>$PLUG-IN` | Ask Claude Code and paste the result (see below) |
| `countText.csx` | `$PLUG-IN<countText,$SEL>$PLUG-IN` | Number of characters (Charu3's `countText.dll`) |
| `addBR.csx` | `$PLUG-IN<addBR,$SEL>$PLUG-IN` | `<br>` at the end of each line (Charu3's `addBR.dll`) |
| `addQuotation.csx` | `$PLUG-IN<addQuotation,> ,$SEL>$PLUG-IN` | Prefix each line with the quote (Charu3's `addQuotation.dll`) |
| `seline.csx` | `$PLUG-IN<seline,2,$SEL>$PLUG-IN` | The given line (Charu3's `seline.dll` / `sline.dll`; copy as `sline.csx` for data that calls `sline`) |

### Calling Claude Code (claude.csx)

Passes an instruction to the [Claude Code](https://docs.anthropic.com/claude-code) `claude` command and pastes the result.
Useful for translating, rewriting or summarizing the selection.

1. Install Claude Code and run `claude` once to log in
2. Copy `claude.csx` into your `plugins` folder
3. Create an item (write `$SEL` in the instruction to include the selection)

    ```
    <charuMACRO>$PLUG-IN<claude,Rewrite this politely:
    $SEL>$PLUG-IN</charuMACRO>
    ```

- Runs `claude -p` (non-interactive). The instruction goes through standard input, with an added instruction to output only the result
- No tools such as reading/writing files or running commands (`--tools ""`). It runs in an empty temporary folder and does not save the session
- Waits up to 5 minutes (`// charu4: timeout=300`). Press **Esc** to cancel; `claude` is terminated too
- To change the model, set `Model` in `claude.csx` to e.g. `"sonnet"`
- The instruction and selection are sent to Anthropic. Make sure the content is OK to send

## Trying without the app (charu4-plugin-run)

`samples/Charu4.PluginRunner` runs and checks a `.csx` without the app (it also works outside Windows).
`Keys.Send` and the like are only printed, not executed.

```bash
dotnet run --project samples/Charu4.PluginRunner -- samples/plugins/surround.csx "[,],abc"
# → [abc]

dotnet run --project samples/Charu4.PluginRunner -- samples/plugins/case.csx camel --sel "hello_big world"
# → helloBigWorld

dotnet run --project samples/Charu4.PluginRunner -- samples/plugins/dateadd.csx "-1,yyyy-MM-dd" --now 2026-01-02
# → 2026-01-01

dotnet run --project samples/Charu4.PluginRunner -- myplugin.csx --check
# compile only and show errors
```

| Option | Description |
|---|---|
| `--sel text` | `Sel` |
| `--clip text` | `Clip` |
| `--now datetime` | Fix `Now` |
| `--check` | Compile only |

### Editor support

With the C# extension, Visual Studio Code highlights `.csx` files. Charu4 variables such as `Arg` are not completed,
so check compile errors with `--check` or the edit dialog's **Validate C#** button (paste the same code into `<charuCS>`).

## Making it a built-in plug-in

Plug-ins bundled with Charu4 are written as C# classes (`IMacroPlugin`).
See [Adding a built-in plug-in](dev/build.md#adding-a-built-in-plug-in) in the developer guide.
