namespace Sunflower.Abstractions

open System
open System.Text
open MessagePack

///
/// Registered and supported graph data templates which
/// client can render. 
///
type GraphType =
    | InstructionBlock = 0
    | MemoryLayout = 1
    | StackFrame = 2
    | InformationBlock = 3
    
type NodeContent =
    /// Instruction block
    | InstructionBlock of
        {| StartOffset: uint64
           EndOffset: uint64
           Lines: (uint64 * string)[] |}
    
    /// VTable / struct / descriptors: Table Offset -> Name -> Value
    | MemoryLayout of
        {| BaseAddress: uint64
           Header: string
           Rows: (string * string * string)[] |}
    
    /// Stack Pointer Analysis
    | StackFrame of
        {| FunctionName: string
           SpDelta: int
           Slots: (int * string)[] |}
    
    /// Base Card (call chains, runtime artifacts, inheritance)
    | InformationBlock of
        {| Title: string
           Subtitle: string
           Badges: string[] |}
[<MessagePackObject(keyAsPropertyName = true)>]
type GraphNode =
    { Id: string
      SubGraphId: string option // If Some("procedure_1000") -> node draws inside subgraph
      FileOffset: uint64 option // AvaloniaHex binding
      Content: NodeContent }

[<MessagePackObject(keyAsPropertyName = true)>]
type GraphEdge =
    { SourceId: string
      TargetId: string
      Label: string option // "true", "far call", "vfunc[2]", "+0x10"
      StyleHint: string }  // "jump_true", "call", "data_ref", "inherit"

[<MessagePackObject(keyAsPropertyName = true)>]
type SubGraphGroup =
    { Id: string
      Title: string
      FileOffset: uint64 option }

[<MessagePackObject(keyAsPropertyName = true)>]
type FlowerGraph =
    { GraphKind: GraphType
      Groups: SubGraphGroup[]
      Nodes: GraphNode[]
      Edges: GraphEdge[] }

[<MessagePackObject(keyAsPropertyName = true)>]
type FlowerGraphContainer =
    { source: string
      title: string
      stamp: string
      graph: FlowerGraph }
    
module FlowerGraphSerializer =
    let private options =
        let resolver = MessagePack.Resolvers.CompositeResolver.Create(
            MessagePack.FSharp.FSharpResolver.Instance,
            MessagePack.Resolvers.ContractlessStandardResolver.Instance)
        MessagePackSerializerOptions.Standard.WithResolver(resolver)

    [<CompiledName "Serialize">]
    let serialize (container: FlowerGraphContainer) : byte[] =
        MessagePackSerializer.Serialize(container, options)

    [<CompiledName "Deserialize">]
    let deserialize (bytes: byte[]) : FlowerGraphContainer =
        MessagePackSerializer.Deserialize<FlowerGraphContainer>(bytes, options)
        
    [<CompiledName "SerializeJson">]
    let serializeJson (container: FlowerGraphContainer) =
        let packBytes = MessagePackSerializer.Serialize<FlowerGraphContainer>(container, options)
        MessagePackSerializer.ConvertToJson(packBytes)
    
    [<CompiledName "ConvertToJson">]
    let convertToJson (bytes: byte[]) =
        MessagePackSerializer.ConvertToJson(bytes)

module NodeContentReader =
    /// <summary>
    ///     C#-friendly accessor for InstructionBlock payload.
    ///     Returns Some((startOffset, endOffset, lines)) or None.
    /// </summary>
    [<CompiledName "TryGetInstructionBlock">]
    let tryGetInstructionBlock (content: NodeContent) : Option<uint64 * uint64 * (uint64 * string)[]> =
        match content with
        | InstructionBlock x -> Some (x.StartOffset, x.EndOffset, x.Lines)
        | _ -> None

    /// <summary>
    ///     C#-friendly accessor for MemoryLayout payload.
    ///     Returns Some((baseAddress, header, rows)) or None.
    /// </summary>
    [<CompiledName "TryGetMemoryLayout">]
    let tryGetMemoryLayout (content: NodeContent) : Option<uint64 * string * (string * string * string)[]> =
        match content with
        | MemoryLayout x ->
            Some (x.BaseAddress, x.Header, x.Rows)
        | _ -> None

    /// <summary>
    ///     C#-friendly accessor for StackFrame payload.
    ///     Returns Some((functionName, spDelta, slots)) or None.
    /// </summary>
    [<CompiledName "TryGetStackFrame">]
    let tryGetStackFrame (content: NodeContent) : Option<string * int * (int * string)[]> =
        match content with
        | StackFrame x ->
            Some (x.FunctionName, x.SpDelta, x.Slots)
        | _ -> None

    /// <summary>
    ///     C#-friendly accessor for InformationBlock payload.
    ///     Returns Some((title, subtitle, badges)) or None.
    /// </summary>
    [<CompiledName "TryGetInformationBlock">]
    let tryGetInformationBlock (content: NodeContent) : Option<string * string * string[]> =
        match content with
        | InformationBlock x ->
            Some (x.Title, x.Subtitle, x.Badges)
        | _ -> None
