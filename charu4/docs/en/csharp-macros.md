# C# macros

Write C# code between `<charuCS>` and `</charuCS>` in a snippet, and it runs at paste time and is replaced with
**the result (the value of the last expression, or the value you `return`)**.
You can freely write small text transformations. Your own DLL plug-ins can also be rewritten as [C# plug-ins](#c-plug-ins-csx).

## Examples

Date (in any format):

```
<charuCS>DateTime.Now.ToString("yyyy-MM-dd HH:mm")</charuCS>
```

Uppercase the selected text:

```
<charuCS>Sel.ToUpper()</charuCS>
```

Number the selected lines:

```
<charuCS>string.Join("\r\n", Sel.Split("\r\n").Select((l, i) => $"{i + 1}. {l}"))</charuCS>
```

Multi-line code (return the result with `return`):

```
<charuCS>
var lines = Clip.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
var total = lines.Sum(l => decimal.Parse(l));
return $"合計: {total:N0}";
</charuCS>
```

Combined with key input:

```
<charuCS>Keys.Send("ctrl,a"); return Sel.Trim();</charuCS>
```

## Available variables and functions

| Name | Type | Description |
|---|---|---|
| `Arg` | string | Argument of a C# plug-in (empty in `<charuCS>`) |
| `ScriptDir` | string | Folder of the C# plug-in `.csx` (empty in `<charuCS>`) |
| `Sel` | string | Text that was selected in the target app |
| `Clip` | string | Clipboard contents before execution |
| `Title` | string | This item's title |
| `Data` | string | This item's text (before expansion) |
| `WindowTitle` | string | Title of the target window |
| `Now` | DateTime | Execution time |
| `Cancel` | CancellationToken | Cancelled on Esc or timeout. Pass it when waiting for external processes or network |
| `Keys.Send("key;count;wait")` | | Send keys (same format as [Key macros](macros.md#key-macros)) |
| `Shell("command")` | | Launch a program |
| `Open("file or URL")` | | Open with the associated app |

By default, `System` `System.IO` `System.Linq` `System.Text` `System.Text.RegularExpressions`
`System.Collections.Generic` `System.Net.Http` `System.Globalization` `System.Threading.Tasks` are available.

## C# plug-ins (.csx)

Save C# code as `plugins\<name>.csx` and call it with `$PLUG-IN<name,argument>$PLUG-IN` (the argument is `Arg`).
See [Writing plug-ins](plugins.md) for how to write them, samples, and a tool to try them without the app.

## Details

- Runs after `<charuMACRO>` expansion. The C# result is not expanded further (`<charuMACRO_KEY>`, `$SHELL<...>` etc. in it are not executed either; they are pasted as plain text)
- A `null` return value becomes an empty string; a string array is joined with line breaks
- Identical code is compiled once and reused afterwards, so it is fast (the first run may take about a second)
- If it does not finish within 5 seconds, it times out and pasting is canceled. For slow work, write `// charu4: timeout=seconds` in the code to extend it (up to 10 minutes)
- Items containing C# macros, `$SHELL` or plug-ins run on a background thread, so Charu4 stays responsive.
  After 0.5 seconds the tray icon shows a busy state; press **Esc**, or click the tray icon → **Cancel running macro**, to cancel
- If you switch to another window while it runs, the paste is cancelled so it does not go to the wrong place (except for the input plug-in's dialog)
- Compile and runtime errors are shown as tray notifications, and pasting is canceled
- The **Validate C#** button in the edit dialog checks for compile errors before saving

!!! warning "Security"
    C# macros run arbitrary code with the same privileges as Charu4 (like `$SHELL`).
    When importing data you received from someone else, check its contents before using it ([Security & privacy](security.md)).
