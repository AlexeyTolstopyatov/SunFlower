# Plugin Input Arguments & Workspace Context


<img src="../assets/sunflower.svg" height="128" width="128" align="right">

This document describes how a flower plugin declares its entry-point input arguments, 
how the kernel resolves those inputs from the workspace context, and how the client pre-fills
the clarification dialog with values it already knows.

Code what described here is located by next files:

- `Sunflower.Abstractions/FlowerContext.fs` - `FlowerSource`, `FlowerContext`, `FlowerInputAttribute`.
- `Sunflower.Kernel/Services/FlowerManager.fs` - `FlowerParameter`, the binding logic of `FlowerBinding`, `GetUnresolvedParameters`.
- `Sunflower.Client/Service/WorkspaceService.cs` - `BuildContext`, which assembles the context sources.
- `Sunflower.Client/ViewModel/PluginInvokeDialogViewModel.cs` - the pre-fill heuristic.

## 1. The input model

### 1.1 `FlowerInputAttribute`

A plugin entry point (`CreateAsync`) annotates each parameter with `[FlowerInput]`:

```csharp
public Task<PluginContentView> CreateAsync(
    [FlowerInput(Source = "image", Description = "Target binary")] string filePath,
    [FlowerInput(Source = "debug", Description = "Debug database")] string debugFilePath)
```

- `Source` - the **context source key** the parameter binds to (optional).
- `Description` - shown in the input dialog (optional).

### 1.2 `FlowerParameter`

The kernel reflects over `CreateAsync` at activation time and produces one immutable
`FlowerParameter` per method parameter:

```
{ name, description, valueType, sourceKey, isOptional }
```

- `name` - the C# parameter name (e.g. `filePath`) which gives from `MethodInfo`.
- `valueType` - the declared parameter type (`string`, `byte[]`, `int`, `bool`, ...).
- `sourceKey` - the `[FlowerInput(Source = ...)]` value, or none.
- `isOptional` - inferred from nullable annotations / `[FlowerInput]` presence.

### 1.3 `FlowerSource` / `FlowerSourceKind`

A named, typed unit of data the workspace owns:

```
{ Key, Label, Kind, Value, ValueType }
```

`FlowerSourceKind` values: `Bytes`, `File`, `Database`, `Selection`, `Address`, `Object`, `Overlay`.

### 1.4 `FlowerContext`

The ambient working set a plugin run executes against:

```
{ Sources: Map<string, FlowerSource>; ActiveSource: string option }
```

`ActiveSource` names the "primary" source (normally `image`).

## 2. How the context is built

`WorkspaceService.BuildContext(path)` produces a context with these sources:

| Key      | Kind   | Value                            | Notes |
|----------|--------|----------------------------------|-------|
| `image`  | `File` | the selected/active file path    | always present when a file is open |
| `<role>` | `File` | attached source file path        | one entry per attached source (e.g. `debug`) |

The `ActiveSource` is `"image"`.

## 3. Resolution order (kernel)

`FlowerBinding.tryResolve` binds a parameter to a value in this priority order:

1. **Explicit override** - a value the user typed in the input dialog.
2. **`[FlowerInput(Source = key)]`** - look up `context.Sources[key]`.
3. **Active source** - if the parameter has no `Source`, use `context.ActiveSource` (`image`).
4. **Unique type match** - exactly one source whose `ValueType` is assignable to the parameter type.
5. **Optional null** - the parameter is nullable/optional.
6. Otherwise the parameter is **unresolved**.

`GetUnresolvedParameters` returns the parameters that land in case 6 (plus optional ones that
resolve to `null`). Only those are shown in the clarification dialog.

## 4. Client-side pre-fill

When the dialog opens, `PluginInvokeDialogViewModel` pre-fills each row with a value the
client already knows, so the user only types the genuinely missing arguments.

### 4.1 Reserved workspace keys (internal paths)

`DockWorkspaceViewModel.BuildKnownPaths(imagePath)` builds a case-insensitive map of known
paths. These keys are an internal contract between the client and the pre-fill logic:

| Key        | Meaning |
|------------|---------|
| `image`    | the active file (selected file) path |
| `file`     | alias for the image path |
| `filepath` | alias for the image path |
| `path`     | alias for the image path |
| `input`    | alias for the image path |
| `source`   | alias for the image path |
| `target`   | alias for the image path |
| `binary`   | alias for the image path |
| `data`     | alias for the image path |
| `buffer`   | alias for the image path |
| `<role>`   | each attached source role (e.g. `debug`) maps to its own path |

### 4.2 Name-matching heuristic

`PluginInvokeDialogViewModel.TryPrefill` picks a value for a parameter like this:

1. **Exact name** - if the parameter name matches a known key (case-insensitive), use it.
2. **Debug-like** - if the name contains `debug`, `pdb`, `symbol` or `database`, use the `debug` source.
3. **File-like** - if the name contains `file`, `path`, `image`, `input`, `source`, `target`,
   `binary`, `data` or `buffer`, use the `image` source.
4. Otherwise leave the field empty.

The exact snippet (case 3):

```csharp
if (lower.Contains("file") || lower.Contains("path") || lower.Contains("image")
        || lower.Contains("input") || lower.Contains("source") || lower.Contains("target")
        || lower.Contains("binary") || lower.Contains("data") || lower.Contains("buffer"))
    return known.TryGetValue("image", out var img) ? img : string.Empty;
```

## 5. Example

A plugin declares:

```csharp
CreateAsync(string filePath, string debugFilePath)
```

1. `filePath` is **pre-filled** with the selected file path (matched via `filepath` alias).
2. `debugFilePath` is **pre-filled** with the attached `debug` source path if one is attached
   (matched via the `debug` name hint); otherwise it stays empty and the user fills it in.

This keeps the dialog minimal: known arguments are filled in automatically, and only the
arguments the workspace genuinely does not know about remain for the user to enter.