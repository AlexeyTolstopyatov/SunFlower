# Seed Report (`SeedNode`) - describing structure explicitly

<img src="../assets/sunflower.svg" height="128" width="128" align="right">

A `[Seed]` property may return a `SeedNode` to describe its structure **explicitly**,
instead of relying on the kernel's reflection classifier. Use this when the shape
does not fit the flat `IEnumerable<T>` / single-object model - for example nested,
repeating structures (entry bundles, each with a header table and a list of entries).

Code lives in `Sunflower.Abstractions/SeedNode.fs`; rendering lives in
`Sunflower.Kernel/Writers/FlowerMarkdownWriter.fs` (`FormatSeedNode`).

## The building blocks

| Node                      | Meaning                            | Rendered as |
|---------------------------|------------------------------------|-------------|
| `Section(name, children)` | a sub-heading grouping child nodes | `### name` + nested children |
| `Text(s)`                 | raw text, kept verbatim            | as-is |
| `Lines(items)`            | list of strings                    | bullet list (`- item`) |
| `Scalars(items)`          | plain list numbers                 | one per line, no bullets |
| `Hex(bytes)`              | byte blob                          | `< 8` bytes inline, otherwise `HEX \| ASCII` dump |
| `Table(columns, rows)`    | typed table                        | markdown table with `name:type` headers |
| `Pairs(items)`            | key-value pairs                    | two-column table |

## API Usage: F#

```fsharp
open Sunflower.Abstractions

[<Seed(Name = "Entry Bundles", Description = "manual page text about...")>]
member _.EntryBundles : SeedNode =
    SeedNode.Section("Entry Bundles",
        [ SeedNode.Table(SeedTable(
            [| SeedColumn("bundleType", FlowerType.U1)
                SeedColumn("count", FlowerType.U2)
                SeedColumn("objectNumber", FlowerType.U4) |],
            [| [| "0x01"; "0x02"; "0x0003" |] |]))
          SeedNode.Lines([ "entry 1"; "entry 2"; "entry 3" ])
          SeedNode.Hex(someBytes) ])

member _.Resources : SeedNode = 
    SeedNode.Section("Resource Table", 
    [ [| for rsrc in _.dump.Resources -> SeedNode.DataTable( FlowerReflection.DictionaryToDataTable (rsrc) ) |] ])
```

## API Usage: C#/VB

```csharp
using Sunflower.Abstractions;

[Seed(
    name: "Entry Bundles", 
    description: "manual page text about"
)]
public SeedNode EntryBundles => Seed.Section("Entry Bundles",
    Seed.Table(
        new[] {
            Seed.Column("bundleType", FlowerType.U1),
            Seed.Column("count", FlowerType.U2),
            Seed.Column("objectNumber", FlowerType.U4)
        },
        new[] { new[] { "0x01", "0x02", "0x0003" } }),
    Seed.Lines("entry 1", "entry 2", "entry 3"),
    Seed.Hex(someBytes));

public SeedNode CustomTypeInTable => Seed.Section("File Header",
        Seed.Text("Some description...")
        SeedNode.NewDataTable(FlowerReflection.DictionaryToDataTable<FILE_HEADER>(fhdr))
    );
);
```

## Byte arrays (`Hex`)

Bytes array in explicit and implicit seed node usage are translates into
hexadecimal 8-bit numbers sequence. Depending on the array length the
given seed content will be  
- rendered inline as space-separated hex: `01 02 03` (`if N < 8`);
- rendered as a `HEX | ASCII` dump for else;

```text
00000000  4D 5A 90 00 03 00 00 00  04 00 00 00 FF FF 00 00  |MZ..............|
```

## Typed columns

`SeedColumn(name, flowerType)` renders as `` `name:type` `` in the table header,
using the same `FlowerType` vocabulary as `FlowerReport.forColumnFl`
(`:1`, `:2`, `:4`, `:8`, `:sz`, `:ps`, `:f`, `:s`).

## Rules of thumb

1. Prefer flat `[Seed]` properties (plain objects / `IEnumerable<T>`) when they work -
   the kernel classifies them automatically.
2. Reach for `SeedNode` only for shapes the classifier cannot express (nested/repeating
   groups, byte dumps, raw text).
3. Format values yourself (hex, dates, names). The writer stays a dumb renderer.
4. A single `[Seed]` property returns **one** `SeedNode` (the root of the tree).

## Implicit classification (you can avoid `SeedNode` for a some time)

For a plain `[Seed]` value the kernel picks a renderer automatically:

| Value | Rendered as |
|-------|-------------|
| `byte[]`, `Memory<byte>`, `ReadOnlyMemory<byte>`, `IEnumerable<byte>` | `HEX \| ASCII` dump |
| `string` | raw text |
| `IEnumerable<string>` | bullet list |
| `IEnumerable<scalar>` (`int`, `uint`, `bool`, `enum`, `Guid`, `DateTime`, pointer types…) | raw list |
| `IEnumerable<complex>` | table with `name:type` columns |
| single object / struct | `name:type` / `value` table |

So most simple seeds need no `SeedNode` at all - `SeedNode` is for nesting and
byte dumps you want to shape by hand.