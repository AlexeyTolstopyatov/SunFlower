namespace SunFlower.Abstractions

open MessagePack

//
// CoffeeLake (C) 2026
// Byte-range highlight artifacts produced by [FlowerTarget.Highlight] flowers.
// A highlight maps byte ranges to stable categories; the client maps categories
// to brushes (theme-dependent) and shows the legend.
//

/// <summary>
/// A single highlighted byte range. End is exclusive.
/// </summary>
[<MessagePackObject(keyAsPropertyName = true)>]
type HighlightSegment =
    { Start: uint64
      End: uint64
      Category: string
      Label: string }

/// <summary>
/// Legend entry: maps a category id to a human-readable name.
/// </summary>
[<MessagePackObject(keyAsPropertyName = true)>]
type HighlightLegendEntry =
    { Category: string
      Name: string }

/// <summary>
/// The highlight payload a plugin emits: segments + legend.
/// </summary>
[<MessagePackObject(keyAsPropertyName = true)>]
type FlowerHighlight =
    { Legend: HighlightLegendEntry[]
      Segments: HighlightSegment[] }

/// <summary>
/// Serialized wrapper (mirrors FlowerGraphContainer). Carries the source file the
/// highlight was produced for, so the client can attach it to the matching open tab.
/// </summary>
[<MessagePackObject(keyAsPropertyName = true)>]
type FlowerHighlightContainer =
    { source: string
      title: string
      stamp: string
      highlight: FlowerHighlight }

module FlowerHighlightSerializer =
    let private options =
        let resolver = MessagePack.Resolvers.CompositeResolver.Create(
            MessagePack.FSharp.FSharpResolver.Instance,
            MessagePack.Resolvers.ContractlessStandardResolver.Instance)
        MessagePackSerializerOptions.Standard.WithResolver(resolver)

    [<CompiledName "Serialize">]
    let serialize (container: FlowerHighlightContainer) : byte[] =
        MessagePackSerializer.Serialize(container, options)

    [<CompiledName "Deserialize">]
    let deserialize (bytes: byte[]) : FlowerHighlightContainer =
        MessagePackSerializer.Deserialize<FlowerHighlightContainer>(bytes, options)

    [<CompiledName "ConvertToJson">]
    let convertToJson (bytes: byte[]) =
        MessagePackSerializer.ConvertToJson(bytes)

///
/// Managed builder for highlight payloads.
///
/// Plugins hand in raw byte ranges and these helpers sort them,
/// drop empty ones and merge adjacent same-category runs
/// before the kernel serializes the result into a [*.fhl] file.
///
module FlowerHighlightBuilder =
    let private normalize (segments: HighlightSegment[]) : HighlightSegment[] =
        if isNull segments || segments.Length = 0 then
            [||]
        else
            let sorted = segments |> Array.sortBy _.Start
            let merged = ResizeArray<HighlightSegment>(sorted.Length)
            for s in sorted do
                if s.End > s.Start then
                    if merged.Count > 0
                       && (let last = merged[merged.Count - 1]
                           last.Category = s.Category && last.Label = s.Label && s.Start <= last.End) then
                        let last = merged[merged.Count - 1]
                        merged[merged.Count - 1] <- { last with End = max last.End s.End }
                    else
                        merged.Add s
            merged.ToArray()

    /// <summary>
    /// Builds a <see cref="FlowerHighlight"/> from a legend and raw segments.
    /// Segments are sorted by Start and adjacent same-category runs are merged.
    /// </summary>
    [<CompiledName "Build">]
    let build (legend: HighlightLegendEntry[]) (segments: HighlightSegment[]) : FlowerHighlight =
        { Legend = legend; Segments = normalize segments }
