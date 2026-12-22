namespace Sunflower.Abstractions

open System.Data

/// <summary>
///     A single typed column declaration for a seed table.
///     Rendered as `name:type` by the report writer.
/// </summary>
[<Sealed>]
type SeedColumn(name: string, flowerType: FlowerType) =
    member _.Name = name
    member _.FlowerType = flowerType
    
    new(name: string) = SeedColumn(name, FlowerType.Void)

/// <summary>A key/value pair for a seed report.</summary>
[<Sealed>]
type SeedPair(key: string, value: string) =
    member _.Key = key
    member _.Value = value

/// <summary>
///     A seed table: typed columns + rows of already-formatted strings.
///     Plugins format values themselves (hex, dates, names...) so the writer
///     stays a dumb renderer.
/// </summary>
[<Sealed>]
type SeedTable(columns: SeedColumn[], rows: string[][]) =
    member _.Columns = columns
    member _.Rows = rows

/// <summary>
///     Recursive seed report node.
///
///     A [Seed] property may return a SeedNode to describe its structure
///     explicitly instead of relying on the kernel's reflection classifier.
///     This is the building block for nested/repeating structures (e.g. entry
///     bundles, each with a header table and a list of entries).
/// </summary>
[<RequireQualifiedAccess>]
type SeedNode =
    /// A heading that groups child nodes.
    | Section of name: string * children: SeedNode list
    /// Raw text, kept verbatim.
    | Text of string
    /// Unnumbered (bullet) list of strings.
    | Lines of string list
    /// Plain list of scalars, one per line.
    | Scalars of string list
    /// Byte blob: &lt; 8 bytes rendered inline, otherwise a HEX | ASCII dump.
    | Hex of byte[]
    /// Typed table (columns carry a FlowerType).
    | Table of SeedTable
    /// Existing Data table instead 
    | DataTable of DataTable
    /// Key/value pairs rendered as a two-column table.
    | Pairs of (string * string) list

/// <summary>
///     C#-friendly factory for building SeedNode values.
///     F# plugins can construct the SeedNode union directly.
/// </summary>
[<CompiledName "Seed">]
module Seed =
    [<CompiledName "Section">]
    let section (name: string) (children: SeedNode seq) : SeedNode =
        SeedNode.Section(name, Seq.toList children)

    [<CompiledName "Text">]
    let text (content: string) : SeedNode = SeedNode.Text content

    [<CompiledName "Lines">]
    let lines (items: string seq) : SeedNode = SeedNode.Lines(Seq.toList items)

    [<CompiledName "Scalars">]
    let scalars (items: string seq) : SeedNode = SeedNode.Scalars(Seq.toList items)

    [<CompiledName "Hex">]
    let hex (bytes: byte[]) : SeedNode = SeedNode.Hex bytes

    [<CompiledName "Column">]
    let column (name: string) : SeedColumn =
        SeedColumn(name)

    [<CompiledName "Pair">]
    let pair (key: string) (value: string) : SeedPair = SeedPair(key, value)

    [<CompiledName "Table">]
    let table (columns: SeedColumn seq) (rows: string[] seq) : SeedNode =
        SeedNode.Table(SeedTable(Seq.toArray columns, Seq.toArray rows))

    [<CompiledName "Pairs">]
    let pairs (items: SeedPair seq) : SeedNode =
        SeedNode.Pairs(items |> Seq.map (fun p -> p.Key, p.Value) |> Seq.toList)
    