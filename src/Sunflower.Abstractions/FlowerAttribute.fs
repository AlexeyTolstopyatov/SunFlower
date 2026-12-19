namespace Sunflower.Abstractions

open System
open System.Runtime.InteropServices
//
// CoffeeLake (C) 2026
// This part licensed under MIT
//
// [Flower] attribute tells that object which use it -> will be handled by Kernel API
// as connectable/renderable data model. Other plugin-side API declared in the IFlower interface
//
type FlowerTarget =
    /// This characteristic means the plugin specified
    /// on the program data (embedded structures or nested tables)
    ///
    /// For example: runtime walker or packer
    | Data = 0
    /// This characteristic means the plugin specifies
    /// on the text/code analysis
    ///
    /// Example: disassembler for target CPU architecture
    | Code = 1
    /// This characteristic means that the plugin is specified on statistics
    /// All [Seed]-annotated properties are build in the single MessagePack file
    /// and result will be saved on the disk.
    ///
    /// Example: Flow Control Graph
    | Graph = 2
    /// This characteristic means the plugin produces a byte-range highlight overlay
    /// (segments + legend) rendered onto the open hex view.
    ///
    /// Highlight files applies on existing (already opened) tab of binary
    /// which this file was generated for. (LINK.FHL applies to LINK.EXE opened tab) 
    ///
    /// Example: structural map of a PE / ELF image
    | Highlight = 3
    

/// <summary>
/// This attribute is the main for sunflower plugins
/// Metadata which stores here could be used at the kernel or at the client-side
/// </summary>
[<Sealed>]
[<AttributeUsage(AttributeTargets.Class)>]
type FlowerAttribute(target: FlowerTarget, [<Optional>] extension: string) =
    inherit Attribute()
    let mutable _target: FlowerTarget = target
    let mutable _extension: string =
        if String.IsNullOrEmpty extension then String.Empty else extension
    member val Target: FlowerTarget = _target with get, set
    member val Extension: string = _extension with get, set
