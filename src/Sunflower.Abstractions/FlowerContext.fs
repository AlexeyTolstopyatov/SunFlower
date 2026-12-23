namespace Sunflower.Abstractions

open System
open System.Runtime.InteropServices

//
// CoffeeLake (C) 2026
// This part licensed under MIT
//
// The FlowerContext is the kernel-side view of the user workspace artefacts.
// It replaces the old single "string path" plugin input with a named, typed set of
// data sources an entry point can bind its parameters to.
//

/// <summary>
/// Describes how a source's payload is held and where it lives.
/// </summary>
type FlowerSourceKind =
    | Bytes = 0      // byte[]
    | File = 1       // string path (the degenerate 1.x-4.x form)
    | Database = 2   // Stream / handle to a Sunflower container (".flowerdb")
    | Selection = 3  // address range inside the active image
    | Address = 4    // single address
    | Object = 5     // opaque typed object, runtime-only (never persisted)
    | Overlay = 6   // byte-range highlight overlay (segments + legend)

/// <summary>
/// A named, typed unit of data the workspace owns and the kernel can bind.
/// </summary>
type FlowerSource =
    { Key: string
      Label: string
      Kind: FlowerSourceKind
      Value: obj
      ValueType: Type }

/// <summary>
/// The ambient working set a plugin run executes against.
/// </summary>
type FlowerContext =
    { Sources: Map<string, FlowerSource>
      ActiveSource: string option }

    member me.TryGetSource(key: string) = me.Sources.TryFind key

    member me.TryGet<'T>(key: string) : 'T option =
        me.Sources.TryFind key
        |> Option.bind (fun s -> match s.Value with :? 'T as v -> Some v | _ -> None)

    /// <summary>
    /// C#-friendly factory: builds a context from a flat list of sources.
    /// </summary>
    static member Create(sources: seq<FlowerSource>) : FlowerContext =
        { Sources = sources |> Seq.map (fun s -> s.Key, s) |> Map.ofSeq
          ActiveSource = None }

    static member Create(sources: seq<FlowerSource>, activeSource: string) : FlowerContext =
        { Sources = sources |> Seq.map (fun s -> s.Key, s) |> Map.ofSeq
          ActiveSource = Some activeSource }

/// <summary>
/// Declares how the kernel should bind one entry-point parameter.
/// [Seed] describes the output; [FlowerInput] describes the input.
///
/// Optionality is normally inferred from the parameter itself (int?/byte[]?/string?),
/// so <c>optional</c> is only needed when nullability is not expressed on the type.
/// </summary>
[<AllowNullLiteral>]
[<Sealed>]
[<AttributeUsage(AttributeTargets.Parameter)>]
type FlowerInputAttribute(
    [<Optional; DefaultParameterValue(null: string)>] source: string,
    [<Optional; DefaultParameterValue(null: string)>] description: string) =
    inherit Attribute()

    member _.Source = source
    member _.Description = description

/// <summary>
/// Marks a plugin method as an address/offset converter. The kernel reflects
/// these methods at activation and exposes them to the "Convert Pointer" dialog.
///
/// The method returns Task&lt;T&gt; where T is the strictly-typed conversion result;
/// ref/out/in parameters are not supported (async methods cannot declare them).
/// Method names are irrelevant - only the attribute matters.
/// </summary>
[<AllowNullLiteral>]
[<Sealed>]
[<AttributeUsage(AttributeTargets.Method, AllowMultiple = false)>]
type FlowerConvertAttribute(
    name: string,
    [<Optional; DefaultParameterValue(null: string)>] description: string) =
    inherit Attribute()

    member val Name = name with get, set
    member val Description = description with get, set