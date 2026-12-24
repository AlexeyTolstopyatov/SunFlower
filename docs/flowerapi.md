# Plugins development | usage of `SunFlower.Abstractions` 5.0

<img src="../assets/sunflower256.png" align="right" width="128" height="128">

### Abstract

Since Sunflower 5.0 the plugin model is **data-oriented**. A plugin ("flower") no
longer hard-codes a single file path as its input. Instead it **declares** which
data it needs, and the kernel **resolves** those inputs from the current workspace
context — falling back to an input dialog only when something is missing.

The workspace context is a named, typed set of data sources: the opened image
(`image`), an attached debug database (`debug`), a hex selection, and so on.
This replaces the old single-path `CreateAsync(string path)` model.

## Getting started

1. Create a class library project and reference `SunFlower.Abstractions.dll`.
2. Enable nullable reference types so `byte[]?`/`string?` parameters are
   recognised as optional:

   ```xml
   <PropertyGroup>
     <Nullable>enable</Nullable>
   </PropertyGroup>
   ```

3. Create a class, implement `IFlower` (only `Name` is required), and mark it
   with `[Flower]` and `[FlowerVersionContract(5, 0, 0)]`.
4. Declare a `public Task CreateAsync(...)` entry point whose parameters are the
   declared inputs, annotated with `[FlowerInput]`.
5. Mark the result fields/properties with `[Seed]`.

## Plugin contract

A flower is:

```csharp
using System.Threading.Tasks;
using SunFlower.Abstractions;

[Flower(FlowerTarget.Data)]
[FlowerVersionContract(5, 0, 0)]
public class PeWithDebugFlower : IFlower
{
    [Seed(name: "Sections", description: "PE sections")]
    public ImageSectionHeader[] Sections { get; private set; } = [];

    [Seed(name: "Debug entries", description: "From the attached debug database")]
    public DebugEntry[] DebugEntries { get; private set; } = [];

    public Task CreateAsync(
        [FlowerInput(source: "image")] byte[] image,
        [FlowerInput(source: "debug")] byte[]? debug) => Task.Run(() =>
    {
        // image — bytes of the opened image.
        // debug — bytes of the attached debug database, or null if none.
    });

    public string Name => "PE + Debug";
}
```

> [!WARNING]
> The `[Seed]` properties have a high pririty than `[Seed]` fields!
> The report blocks order equals the properties then fields declaration
order. Don't be sure that runtime migration not breaks the report blocks order.

- **`IFlower` is a marker** — it only requires `Name`. The entry point is
  discovered by reflection as any public instance method named `CreateAsync` that
  returns a `Task`; its signature is free-form (no stub methods).
- **`[Flower(FlowerTarget.X)]`** — presentation mode (`Data`, `Code`, `Graph`) and
  optionally the result file extension, e.g. `[Flower(FlowerTarget.Data, "md")]`.
- **`[FlowerVersionContract(5, 0, 0)]`** — must match the kernel major version.
- **`[Seed(name, description)]`** — marks an output property/field.
- **`[FlowerInput(source, optional, description)]`** — declares an input binding.

> [!TIP]
> I've made a solution to give a minimal way to catch runtime errors - 
> removed previous `Status` field. 
> 
> If plugin fails (i.e. throws exception) the client side
> doesn't emit resulting file. Client will show message dialog with plugin
> fail details. No more. 

## Entry-point parameters

Each parameter is resolved against the workspace context, in this order:

1. an explicit value from the input dialog;
2. the context slot named by `[FlowerInput(source: "...")]`;
3. the active source (`image`);
4. a unique source whose type matches the parameter type;
5. `null` when the parameter is optional.

### Supported parameter types

| .NET type | Dialog input |
|-----------|--------------|
| `string`  | text / file path |
| `byte[]`  | file picker ("Browse") |
| `bool`    | `true` / `false` |
| `byte`, `sbyte`, `short`, `ushort`, `int`, `uint`, `long`, `ulong` | integer, decimal or `0x`-hex |
| `float`, `double`, `decimal` | number |

### Optional parameters

A parameter is optional when it is **nullable**:

- `int?`, `bool?` — nullable value types (always detected);
- `byte[]?`, `string?` — nullable reference types (requires `<Nullable>enable</Nullable>`).

Optional parameters that cannot be resolved become `null` — **no exception is thrown**.
They are still offered in the input dialog so the user can fill them in; leaving
them blank means `null`.

A **required** parameter (no `?`) that cannot be resolved opens the input dialog and
must be filled before the plugin runs.

## Results decorators | `FlowerReport` and `FlowerReflection`

For better view of given result, you can use `FlowerReport` module.
 - `FlowerReport.SafeString(string)` - Shield .NET string
 - `FlowerReport.ForColumn(string, Type)` - Column name with shorten type
 - `FlowerReport.ForColumnFl(string, FlowerType)` - Column name with shorten type
 - `FlowerReport.ForColumnStr(string, string)` - Column name with custom string-defined type
 - `FlowerReport.FarHexString(byte, byte, bool)` - Traditional view of FAR pointer
 - `FlowerReport.Far32HexString(byte, uint16, bool)` - Traditional view of FAR32 pointer

If you want to represent array or list of something, `FlowerReflection` module helps:
 - `FlowerReflection.GetNameValueTable<T>(T)` - `struct/class` into DataTable instance
 - `FlowerReflection.ListToDataTable<T>(IEnumerable<T>)` - List of one typed instances into DataTable