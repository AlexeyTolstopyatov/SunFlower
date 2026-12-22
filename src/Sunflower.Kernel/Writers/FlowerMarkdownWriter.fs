//
// CoffeeLake (C) 2024-2026
// This module represents "markdown" syntax writer API
// To describe records what were made by external sunflower plugin
// into the text document.
//
// @creator: atolstopyatov2017@vk.com
//
module Sunflower.Kernel.Writers.FlowerMarkdownWriter

open System
open System.Collections.Generic
open System.Data
open System.Text
open Microsoft.FSharp.Core
open Sunflower.Abstractions

// Module abstract ends. Result of IFlowerSeed interface into collection of results
// supports some casts:
//  - Strings       IEnumerable<string> based
//  - Bytes         Byte[]
//  - DataTable     System.Data.DataTable
// Support of "Type -> Text" converters will be implemented here

/// <summary>
/// Smart cast into text
/// Supports:
///  - IEnumerable{string} derived types
///  - String
/// </summary>
[<CompiledName "FormatStrings">]
let formatStrings (lines: obj) : string =
    match lines with
    | :? IEnumerable<String> as e -> "\n" + String.Join("\n", e) + "\n"
    | :? String as s -> s
    | _ -> $"\n`bad cast of this line {lines.GetType()}`\n"

/// <summary>
/// Cast of DataTable into Markdown table for the document
/// NULL-contained fields will be empty strings-paddings in the table
/// </summary>
/// <param name="table">target table</param>
[<CompiledName "FormatTable">]
let formatTable (table: DataTable) : string =
    let buffer: List<string> = List<string>()

    let safeToString (value: obj) =
        if Convert.IsDBNull(value) then
            " " // Empty cell (<null> dont need anymore)
        else
            $"%O{value}"

    let add (s: string) = buffer.Add s
    let rows = table.Rows |> Seq.cast<DataRow>
    let columns = table.Columns |> Seq.cast<DataColumn>

    let columnWidths =
        columns
        |> Seq.map (fun col ->
            let headerWidth = col.ColumnName.Length

            let contentWidth =
                rows
                |> Seq.map (fun row -> safeToString row[col] |> String.length)
                |> Seq.append [ headerWidth ]
                |> Seq.max

            (col.Ordinal, (contentWidth + 2)))
        |> Map.ofSeq
    // Draw Headers
    // | Head:s | Example:sz |
    columns
    |> Seq.map (fun col -> col.ColumnName.PadRight(columnWidths[col.Ordinal] - 2))
    |> String.concat " | "
    |> sprintf "| %s |"
    |> add
    // |--------|------------|
    columns
    |> Seq.map (fun col -> String('-', columnWidths[col.Ordinal] - 2))
    |> String.concat "-|-"
    |> sprintf "|-%s-|"
    |> add
    // Draw values
    rows
    |> Seq.iter (fun row ->
        columns
        |> Seq.map (fun col -> row[col] |> safeToString |> _.PadRight(columnWidths[col.Ordinal] - 2))
        |> String.concat " | "
        |> sprintf "| %s |"
        |> add)

    String.Join('\n', buffer)

/// <summary>
///     Renders a byte blob: fewer than 8 bytes inline, otherwise a HEX | ASCII dump.
/// </summary>
[<CompiledName "FormatHexDump">]
let formatHexDump (bytes: byte[]) : string =
    if bytes.Length < 8 then
        bytes |> Array.map (fun b -> b.ToString("X2")) |> String.concat " "
    else
        let sb = StringBuilder(bytes.Length * 4)
        let mutable off = 0
        while off < bytes.Length do
            let n = min 16 (bytes.Length - off)
            let hex =
                [| for j in 0 .. 15 ->
                       if j < n then bytes[off + j].ToString("X2") else "  " |]
                |> String.concat " "
            let ascii = StringBuilder()
            for j in 0 .. n - 1 do
                let b = bytes[off + j]
                ascii.Append(if b >= 32uy && b <= 126uy then char b else '.') |> ignore
            sb.AppendLine($"{off:X8}  {hex}  |{ascii}|") |> ignore
            off <- off + n
        sb.ToString()

/// <summary>
/// Works for shortened form table constructions (if datatable is large object)
/// </summary>
/// <param name="table"></param>
let private seedTableToDataTable (table: SeedTable) : DataTable =
    let dt = new DataTable()
    for c in table.Columns do
        let cn = if c.FlowerType = FlowerType.Void then c.Name else FlowerReport.forColumnFl(c.Name, c.FlowerType)
        dt.Columns.Add() |> ignore
    for row in table.Rows do
        dt.Rows.Add(row |> Array.map box) |> ignore
    dt

/// <summary>
///     Renders a recursive seed report node to Markdown.
/// </summary>
[<CompiledName "FormatSeedNode">]
let rec formatSeedNode (node: SeedNode) : string =
    match node with
    | SeedNode.Section (name, children) ->
        let sb = StringBuilder()
        sb.AppendLine($"### {name}") |> ignore
        for c in children do
            sb.AppendLine(formatSeedNode c) |> ignore
        sb.ToString()
    | SeedNode.Text s -> s + "\n"
    | SeedNode.Lines items -> items |> Seq.map (fun i -> $" - {i}") |> String.concat "\n"
    | SeedNode.Scalars items -> String.concat "\n" items
    | SeedNode.Hex bytes -> formatHexDump bytes
    | SeedNode.Table table -> formatTable (seedTableToDataTable table) + "\n"
    | SeedNode.DataTable dt -> formatTable dt + "\n"
    | SeedNode.Pairs pairs ->
        let table =
            SeedTable(
                [| SeedColumn("Key", FlowerType.AnyStr); SeedColumn("Value", FlowerType.AnyStr) |],
                pairs |> Seq.map (fun (k, v) -> [| k; v |]) |> Seq.toArray)
        formatTable (seedTableToDataTable table)

/// <summary>
/// Returns sum of strings divided by new line escape character
/// <example language="FSharp">
/// <code>
/// let content = "Let's build a markdown list"
///     |+ " - Item1"
///     |+ " - Item2"
///     |+ " - Item3"
/// {EOL}
/// </code>
/// This variable stores string:
/// <code>
/// Let's build a markdown list
///  - Item1
///  - Item2
///  - Item3
/// </code>
/// </example>
/// </summary>
/// <param name="a"></param>
/// <param name="b"></param>
let private (|+) (a: String) (b: String) = a + b + "\n"

/// <summary>
/// Transforms all Regions collection into one Markdown written next
///
/// Warning: The Writers algorithm will be rewritten next time
/// Reason: FlowerResults contains boxed values and unboxing mechanism
/// couldn't be one-typed. (FlowerResult collection can contain different
/// typed entries)
/// </summary>
/// <param name="list"></param>
[<CompiledName "FormatTables">]
let formatTables (list: IEnumerable<DataTable>) =
    let regs = list
               |> Seq.map formatTable

    String.Join("\n", regs) |+ "\n"

