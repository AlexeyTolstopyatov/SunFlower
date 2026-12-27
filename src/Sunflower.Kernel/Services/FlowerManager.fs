namespace Sunflower.Kernel.Services

open System
open System.Collections.Concurrent
open System.Collections.Generic
open System.Data
open System.Diagnostics
open System.IO
open System.Reflection
open System.Text
open System.Threading.Tasks
open Sunflower.Kernel
open Sunflower.Abstractions
open Microsoft.FSharp.Collections
open Sunflower.Kernel.Writers

//
// CoffeeLake 2025-*
// This code licensed under MIT. Please see GitHub repo documentation.
// @creator: atolstopyatov2017@vk.com
//
//   *** coffeelake last words *** 
// I know and I regret about that nobody can use plugins based on just string input parameter.
// This is a worst decision which I need to fix. Now testable decision is a Sunflower Executable service
// which accepts [anytype] argument slice and provides metadata for each entry point parameter.
//
// The previous template entry point
//          CreateAsync(string path) => Task.CompletedTask;
//
// Transforms into something like this:
//          CreateAsync([Hint("Program Image Bytes")] byte[] imageBytes, [Hint("Extern Debug Source")] byte[]? debugBytes)
//              => Task.CompletedTask;
//
// Where parameter count value is variable. One strict limit what I have - upcast bounds.
// Sunflower Executive service looks into FlowerData struct, extracts FlowerData.meta field
// and builds table about selected flower extension:
// Example what I have:
//
//          PEDumpFlower -> | "Program Image Bytes" | System.Byte[] |           |
//                          | "Extern Debug Source" | System.Byte[] | Optional  |
//                                  |
//                                  +-----------------> [ D:\WindowsSDK\kernelbase.pdb ][Browse]
//
// User has a dialog which contains PEDumpFlower table and textboxes "[ ............. ][Browse]" 
// where it can put anytype (object) which translates into current parameter type. Very fragile...
// Then after user decision kernel async calls IFlower instance entry point with given activated params.
// Next kernel process described in repository docs and never mutated.
//
// [17.12.2026]
// The plugin model is in active test stage. It so much better than I had before.  
/// <summary>
/// Immutable description of one entry-point parameter, computed once at activation.
/// The runtime value is resolved per-run against a FlowerContext.
/// </summary>
type public FlowerParameter =
    { name: string
      description: string
      valueType: Type
      sourceKey: string option
      isOptional: bool
      position: int }

    member public me.Name = me.name
    member public me.Description = me.description
    member public me.ValueType = me.valueType
    member public me.SourceKey = me.sourceKey
    member public me.IsOptional = me.isOptional
    member public me.Position = me.position

/// <summary>
/// Descriptor of one converter method exposed by a plugin. Built at activation.
/// The converter is invoked on the already-activated plugin instance, so its parsed
/// state (pages, object tables...) is reused without re-initialization.
/// </summary>
type public ConverterDescriptor =
    { name: string
      description: string
      returnType: Type
      inputs: FlowerParameter[]
      method: MethodInfo
      instance: IFlower }

    member public me.Name = me.name
    member public me.Description = me.description
    member public me.ReturnType = me.returnType
    member public me.Inputs = me.inputs

    /// <summary>Invokes the converter off the UI thread and returns its boxed result.</summary>
    member public me.InvokeAsync(values: obj[]) : Task<obj> =
        Task.Run<obj>(fun () ->
            let task = me.method.Invoke(me.instance, values) :?> Task
            task.GetAwaiter().GetResult()
            task.GetType().GetProperty("Result").GetValue(task))

/// <summary>
/// Internal reflection helpers: entry-point discovery and context-based argument binding.
/// </summary>
module internal FlowerBinding =
    /// <summary>
    /// Finds the flower entry point: the public instance method named "CreateAsync".
    /// Prefers the overload with the most parameters (the declarative, multi-input form)
    /// and falls back to the single string overload used by older single-path plugins.
    /// </summary>
    let getEntryMethodInfo (t: Type) : MethodInfo =
        t.GetMethods(BindingFlags.Public ||| BindingFlags.Instance)
        |> Array.filter (fun m -> m.Name = "CreateAsync" && not m.IsSpecialName)
        |> Array.sortByDescending _.GetParameters().Length
        |> Array.tryHead
        |> Option.defaultWith (fun () -> invalidOp $"No 'CreateAsync' entry point on type {t.FullName}")

    /// <summary>
    /// True when a C# NullableAttribute marks a reference as nullable (byte value 2).
    /// NullableAttribute has two ctors: NullableAttribute(byte) for a flat reference,
    /// and NullableAttribute(byte[]) for nested/element annotations.
    /// </summary>
    let private nullableAttrHasNullable (a: CustomAttributeData) : bool =
        a.ConstructorArguments
        |> Seq.tryHead
        |> Option.map (fun arg ->
            match arg.Value with
            | :? byte as b -> b = 2uy
            | :? System.Collections.ObjectModel.ReadOnlyCollection<CustomAttributeTypedArgument> as items ->
                items |> Seq.exists (fun x -> match x.Value with :? byte as b -> b = 2uy | _ -> false)
            | _ -> false)
        |> Option.defaultValue false

    /// <summary>
    /// True when the parameter is nullable: a Nullable value type (int?, bool?) or a
    /// reference type annotated nullable via C# 8+ (byte[]?, string?). Reference
    /// nullability is carried by the compiler-generated NullableAttribute, not the type.
    /// </summary>
    let private isNullableParameter (p: ParameterInfo) : bool =
        Nullable.GetUnderlyingType(p.ParameterType) <> null
        || p.GetCustomAttributesData()
           |> Seq.exists (fun a ->
               a.AttributeType.FullName = "System.Runtime.CompilerServices.NullableAttribute"
               && nullableAttrHasNullable a)

    /// <summary>
    /// Builds the immutable parameter descriptors from the discovered entry method.
    /// </summary>
    let buildParameters (method: MethodInfo) : FlowerParameter[] =
        method.GetParameters()
        |> Array.mapi (fun index p ->
            let input = p.GetCustomAttribute<FlowerInputAttribute>()
            let sourceKey =
                if isNull input || String.IsNullOrWhiteSpace input.Source then None
                else Some input.Source
            // Optionality comes from the nullable context only (int?/byte[]?/string?).
            // A plain [FlowerInput] marker does NOT make a parameter optional.
            let isOptional =
                p.IsOptional
                || p.HasDefaultValue
                || isNullableParameter p
            
            let description =
                if not (isNull input) && not (isNull input.Description) then input.Description
                else String.Empty

            { name = p.Name
              description = description
              valueType = p.ParameterType
              sourceKey = sourceKey
              isOptional = isOptional
              position = index })

    /// <summary>Finds all converter methods on a plugin type (marked with [FlowerConvert]).</summary>
    let getConvertMethods (t: Type) : MethodInfo[] =
        t.GetMethods(BindingFlags.Public ||| BindingFlags.Instance)
        |> Array.filter (fun m ->
            not m.IsSpecialName && not (isNull (m.GetCustomAttribute<FlowerConvertAttribute>())))

    /// <summary>Builds converter descriptors from all [FlowerConvert] methods.</summary>
    let buildConverters (instance: IFlower) : ConverterDescriptor[] =
        getConvertMethods (instance.GetType())
        |> Array.map (fun m ->
            let attr = m.GetCustomAttribute<FlowerConvertAttribute>()
            let ret = m.ReturnType
            let returnType =
                if ret.IsGenericType && ret.GetGenericTypeDefinition() = typedefof<Task<_>> then
                    ret.GetGenericArguments()[0]
                else
                    ret
            { name = attr.Name
              description = attr.Description
              returnType = returnType
              inputs = buildParameters m
              method = m
              instance = instance })

    /// <summary>
    /// Adapts a bound source value to the parameter type. Currently supports the
    /// file-path to bytes coercion; every other mismatch is an explicit error.
    /// </summary>
    let private adapt (p: FlowerParameter) (src: FlowerSource) : obj =
        if p.valueType.IsInstanceOfType src.Value then src.Value
        elif p.valueType = typeof<byte[]> && src.Kind = FlowerSourceKind.File then
            File.ReadAllBytes(src.Value :?> string) :> obj
        else
            invalidOp $"Cannot bind source '{src.Key}' ({src.Kind}) to parameter '{p.name}' of type {p.valueType.FullName}"

    /// <summary>
    /// True when a source's payload can be adapted to the parameter type
    /// (the runtime value already matches, or a File source coerces to byte[]).
    /// </summary>
    let private canAdapt (p: FlowerParameter) (src: FlowerSource) : bool =
        (not (isNull src.Value) && p.valueType.IsInstanceOfType src.Value)
        || (p.valueType = typeof<byte[]> && src.Kind = FlowerSourceKind.File)

    /// <summary>
    /// Tries to bind one parameter to a value. Returns None when no source matches
    /// and the parameter is not optional. Priority: explicit override,
    /// then [FlowerInput(source=...)] slot, then (for the primary parameter) the
    /// active source, then a unique type match among the auxiliary sources,
    /// then the optional default.
    /// </summary>
    let tryResolve (ctx: FlowerContext) (overrides: Map<string, obj>) (p: FlowerParameter) : obj option =
        match overrides.TryFind p.name with
        | Some v -> Some v
        | None ->
            let byKey =
                match p.sourceKey with
                | Some key -> ctx.Sources.TryFind key
                | None -> None

            match byKey with
            | Some src -> Some(adapt p src)
            | None ->
                if p.position = 0 then
                    // primary parameter -> the active source (the image)
                    match ctx.ActiveSource with
                    | Some key -> ctx.Sources.TryFind key |> Option.map (adapt p)
                    | None -> if p.isOptional then Some null else None
                else
                    // auxiliary parameter -> unique type match among non-active sources
                    let matches =
                        ctx.Sources
                        |> Map.toSeq
                        |> Seq.filter (fun (key, src) -> ctx.ActiveSource <> Some key && canAdapt p src)
                        |> Seq.map snd
                        |> Seq.toList

                    match matches with
                    | [ s ] -> Some(adapt p s)
                    | _ -> if p.isOptional then Some null else None

    /// <summary>
    /// Resolves a parameter or throws with a descriptive message. Used at invoke time.
    /// </summary>
    let resolve (ctx: FlowerContext) (overrides: Map<string, obj>) (p: FlowerParameter) : obj =
        match tryResolve ctx overrides p with
        | Some v -> v
        | None -> invalidOp $"No source available for parameter \"{p.name}\""

/// <summary>Shared reflection caches for the seed classifier.</summary>
module internal FlowerReflectionCache =
    let reflectionType =
        typeof<FlowerContext>.Assembly.GetType("Sunflower.Abstractions.FlowerReflection")
    
    let listTableMethod = reflectionType.GetMethod("ListToDataTable")
    let dictTableMethod = reflectionType.GetMethod("DictionaryDataTable")

    let listTableMethods = ConcurrentDictionary<Type, MethodInfo>()
    let dictTableMethods = ConcurrentDictionary<Type, MethodInfo>()

type public FlowerData =
    { instance: IFlower
      kind: FlowerTarget
      version: Version
      extension: string
      onRenderError: string -> unit
      parameters: FlowerParameter[]
      converters: ConverterDescriptor[] }

    member public me.Instance = me.instance
    member public me.Kind = me.kind
    member public me.Version = me.version
    member public me.Extension = me.extension
    member public me.Parameters = me.parameters
    member public me.Converters = me.converters
    /// <summary>
    /// Returns the parameters that have no concrete value in the given context:
    /// required ones (must be collected) and optional ones (may be left blank).
    /// The client uses this to decide whether an input dialog is required.
    /// </summary>
    [<CompiledName "GetUnresolvedParameters">]
    member me.getUnresolvedParameters(ctx: FlowerContext) : FlowerParameter[] =
        me.parameters
        |> Array.filter (fun p ->
            match FlowerBinding.tryResolve ctx Map.empty p with
            | None -> true            // required, no source
            | Some v -> isNull v) // optional, resolved to null
    /// <summary>
    /// Enumerate all properties/fields of [Flower] object which have a [Seed] metadata.
    /// If given language entry is a public field or property instance, which has a [Seed]
    /// attribute, it will be included into flower seed collection.
    ///
    /// Basic class which implements IFlower interface doesn't have properties except the Flower name
    /// (IFlower.Name) 
    /// </summary>
    [<CompiledName "EnumerateFlowerSeeds">]
    member me.enumerateFlowerSeeds() =
        let props =
            me.instance.GetType().GetProperties(BindingFlags.Public ||| BindingFlags.Instance)

        let fields =
            me.instance.GetType().GetFields(BindingFlags.Public ||| BindingFlags.Instance)

        seq {
            for p in props do
                let attr = p.GetCustomAttribute<SeedAttribute>()
                if not (isNull attr) && not attr.Skip then
                    yield (attr.Name, attr.Description, p.GetValue(me.instance))
                    
            for f in fields do
                let attr = f.GetCustomAttribute<SeedAttribute>()
                if not (isNull attr) && not attr.Skip then
                    yield (attr.Name, attr.Description, f.GetValue(me.instance))
                                
        }
        |> Seq.toList
    /// <summary>
    /// Emits a *.fgr (Flower Graph) MessagePack file with graph details
    /// </summary>
    /// <param name="sourcePath"></param>
    [<CompiledName "RenderFlowerGraphBinary">]
    member me.renderFlowerGraphBinary(sourcePath: string) : byte[] =
        let buildGraphDocument (sourcePath: string) : FlowerGraphContainer option =
            me.enumerateFlowerSeeds ()
            |> List.tryPick (fun (name, _, instance) ->
                match instance with
                | :? FlowerGraph as graph ->
                    Some { source = sourcePath
                           title = if String.IsNullOrWhiteSpace(name) then me.instance.Name else name
                           stamp = DateTime.UtcNow.ToString("yyyy-MM-dd")
                           graph = graph }
                | _ -> None)
        try
            match buildGraphDocument sourcePath with
            | Some doc ->
                let resolver = MessagePack.Resolvers.CompositeResolver.Create(
                    MessagePack.FSharp.FSharpResolver.Instance,
                    MessagePack.Resolvers.ContractlessStandardResolver.Instance
                )
                let options = MessagePack.MessagePackSerializerOptions.Standard.WithResolver(resolver)
                MessagePack.MessagePackSerializer.Serialize(doc, options)
            | None ->
                me.onRenderError $"Graph Render Error: {me.instance.Name} has no [Seed] of type FlowerGraph"
                [||]
        with ex ->
            me.onRenderError $"**Graph Render Error:** {ex.Message}"
            [||]

    /// <summary>
    /// Emits a *.fhl (Flower Highlight) MessagePack file with byte-range highlights
    /// </summary>
    [<CompiledName "RenderHighlightBinary">]
    member me.renderHighlightBinary(sourcePath: string) : byte[] =
        let buildDocument (sourcePath: string) : FlowerHighlightContainer option =
            me.enumerateFlowerSeeds ()
            |> List.tryPick (fun (name, _, instance) ->
                match instance with
                | :? FlowerHighlight as highlight ->
                    Some { source = sourcePath
                           title = if String.IsNullOrWhiteSpace(name) then me.instance.Name else name
                           stamp = DateTime.UtcNow.ToString("yyyy-MM-dd")
                           highlight = highlight }
                | _ -> None)
        try
            match buildDocument sourcePath with
            | Some doc -> FlowerHighlightSerializer.serialize doc
            | None ->
                me.onRenderError $"Highlight Render Error: {me.instance.Name} has no [Seed] of type FlowerHighlight"
                [||]
        with ex ->
            me.onRenderError $"**Highlight Render Error:** {ex.Message}"
            [||]

    /// <summary>
    /// The most painful function. Skip the entry or make a special (empty) tag 
    /// </summary>
    member me.render() =
        let builder = StringBuilder()
        let tryElementType (ty: Type) : Type option =
            if ty.IsArray then
                Some (ty.GetElementType())
            else
                ty.GetInterfaces()
                |> Seq.tryFind (fun i ->
                    i.IsGenericType &&
                    i.GetGenericTypeDefinition() = typedefof<IEnumerable<_>>)
                |> Option.map (fun i -> i.GetGenericArguments()[0])
        /// If "dynamic created" object presents an array, then
        /// me.render() method must know "is this object empty?" because of
        /// empty tables are "shitting?" in the file report
        let isEnumerableDynamicEmpty (t: obj) = 
            // The Enumerable objects comparison is a procedure much simpler
            // because of Type metadata tells about (IsArray property) object characteristics.
            // All arrays are IEnumerable-inherited objects. 
            //
            // I have all rights to "trim" object's functional to the IEnumerable  
            match t with
            | :? System.Collections.ICollection as c -> c.Count = 0
            | :? System.Collections.IEnumerable as e -> e |> Seq.cast<obj> |> Seq.length = 0
            | _ -> UnreachableException $"Hey, {t.GetType().FullName}! You aren't iterable!" |> raise
        /// Compares object with just-activated empty object 
        /// If comparison successful then [Seed] entry skips and name marks as empty
        /// (or no result :D)
        let isDynamicEmpty(t: 'T) = 
            // I hope is works correct, because of two val/ref types comparison
            // is a strange process. All whole types are inherits Object implicitly
            // but Generic methods have less methods than default object type
            //
            // yo, coffelake made a stupid way to escape F# types :D
            let ty = t.GetType()
            try
                // Once thing: If object really contain zeroes or has a default filled form
                // The first script is needed to catch and skip (set "Zero Filled" marker)
                // The second is needed to be just skipped then render as it is. 
                let empty = Activator.CreateInstance ty :?> 'T // No parameterless constructor found
                
                Object.Equals(empty, t)
            with | _ -> false
                
        let presentText (_, _, instance: obj) = 
            try
                match instance.GetType().IsArray with
                | true -> 
                    instance :?> IEnumerable<string>
                    |> Seq.iter (fun substring -> 
                        substring
                        |> string
                        |> builder.AppendLine
                        |> ignore)
                | false -> 
                    instance.ToString()
                        |> builder.AppendLine
                        |> ignore 
            with ex ->
                me.onRenderError "### Render Error (text)"
                me.onRenderError $"**{ex.GetType().Name}:** {ex}"
                // "### Render Error (text)"
                //     |> builder.AppendLine
                //     |> ignore
                // $"**{ex.GetType().Name}:** {ex}"
                //     |> builder.AppendLine
                //     |> ignore
        /// Given by <c>GetType().GetValue()</c> Object instance holds
        /// constraints and type metadata, but this is not used unfortunately in this code scope
        ///
        /// Language runtime doesn't unbox concrete type and
        /// generic methods from <c>FlowerReflection</c> don't apply
        /// given object instance as a generic type.
        ///
        /// That's why I need too much reflection
        let fromEnumerableDynamic(t: obj) =
            let typ = tryElementType (t.GetType()) |> Option.defaultValue typeof<obj>
            let method =
                FlowerReflectionCache.listTableMethods.GetOrAdd(
                    typ, fun ty -> FlowerReflectionCache.listTableMethod.MakeGenericMethod([| ty |]))

            method.Invoke(null, [| t |]) :?> DataTable
        
        let fromDynamic(t: obj) =
            let typ = t.GetType()
            let method =
                FlowerReflectionCache.dictTableMethods.GetOrAdd(
                    typ, fun ty -> FlowerReflectionCache.dictTableMethod.MakeGenericMethod([| ty |]))

            method.Invoke(null, [| t |]) :?> DataTable
        /// Formats a scalar value as text (hex for pointers, dates, strings...).
        let getValueString (value: obj) : string =
            match value with
            | null -> String.Empty
            | :? uint8 | :? int8 as b -> $"0x{b:X2}"
            | :? uint16 | :? int16 as w -> $"0x{w:X4}"
            | :? uint32 | :? int32 as dw -> $"0x{dw:X8}"
            | :? uint64 | :? int64 as qw -> $"0x{qw:X16}"
            | :? DateTime as dt -> dt.ToString("yyyy-MM-dd HH:mm:ss")
            | :? bool as b -> if b then "true" else "false"
            | :? array<Char> as sz -> sz |> String |> FlowerReport.safeString |> sprintf "`%s`"
            | :? array<Byte> as ps -> ps |> Encoding.ASCII.GetString |> FlowerReport.safeString |> sprintf "`%s`"
            | _ -> value.ToString()

        let isScalarType (ty: Type) =
            ty.IsPrimitive || ty.IsEnum
            || ty = typeof<string> || ty = typeof<decimal> || ty = typeof<char>
            || ty = typeof<Guid> || ty = typeof<DateTime> || ty = typeof<DateTimeOffset>
            
        /// Classifies a seed value and renders it (without the "### name" header).
        let renderSeedValue (t: obj) : string =
            match t with
            | null -> String.Empty
            | :? SeedNode as node -> FlowerMarkdownWriter.formatSeedNode node
            | :? array<Byte> as bytes -> FlowerMarkdownWriter.formatHexDump bytes
            | :? ReadOnlyMemory<byte> as rom -> FlowerMarkdownWriter.formatHexDump (rom.ToArray())
            | :? Memory<byte> as mem -> FlowerMarkdownWriter.formatHexDump (mem.ToArray())
            | :? string as s -> s
            | _ ->
                match tryElementType (t.GetType()) with
                | Some elem when elem = typeof<byte> ->
                    (t :?> System.Collections.IEnumerable)
                    |> Seq.cast<byte>
                    |> Seq.toArray
                    |> FlowerMarkdownWriter.formatHexDump
                | Some elem when elem = typeof<string> ->
                    t
                    |> FlowerMarkdownWriter.formatStrings
                | Some elem when isScalarType elem ->
                    (t :?> System.Collections.IEnumerable)
                    |> Seq.cast<obj>
                    |> Seq.map getValueString
                    |> String.concat "\n"
                | Some _ ->
                    fromEnumerableDynamic t
                    |> FlowerMarkdownWriter.formatTable
                | None ->
                    fromDynamic t
                    |> FlowerMarkdownWriter.formatTable
        
        let presentDynamic (name: string, description: string, t: obj) =
            try
                if t.GetType().IsArray && isEnumerableDynamicEmpty t then
                    $"### {name} (No elements)" |> builder.AppendLine |> ignore
                elif not (t.GetType().IsArray) && isDynamicEmpty t then
                    $"### {name} (Zero filled)" |> builder.AppendLine |> ignore
                else
                    $"### {name}"
                        |> builder.AppendLine
                        |> ignore
                        
                    description
                        |> builder.AppendLine
                        |> ignore
                    
                    renderSeedValue t
                        |> builder.AppendLine
                        |> ignore
            with ex ->
                me.onRenderError $"### {name} (Render Error)"
                me.onRenderError $"**{ex.GetType().Name}:** {ex.Message}"
                $"### {name} (Render Error)"
                    |> builder.AppendLine
                    |> ignore
                $"**{ex.GetType().Name}:** {ex.Message}"
                    |> builder.AppendLine
                    |> ignore
        try
            match me.kind with
            | FlowerTarget.Data -> me.enumerateFlowerSeeds () |> Seq.iter presentDynamic
            | FlowerTarget.Code -> me.enumerateFlowerSeeds () |> Seq.iter presentText
            | FlowerTarget.Graph -> ArgumentException "Call renderBinary(appliedPath) to use it" |> raise
            | _ -> NotSupportedException "Sorry, given flower target not supported in this version" |> raise
        with ex ->
            me.onRenderError $"**Render Error:** {ex.Message}"
            $"**Render Error:** {ex.Message}" |> builder.AppendLine |> ignore

        // Produce toxic waste
        builder.ToString()
///
/// Sunflower plugins manager with Fluent API for C#/VB.net client side
///
[<FlowerVersionContract(5, 0, 0)>]
type FlowerManager() =
    let mutable flowers: CorList<FlowerData> = CorList()
    let mutable messages: ConcurrentBag<string> = ConcurrentBag()
    /// <summary>
    /// Writes message to Kernel messages storage (CorList of strings)
    ///
    /// Client can read this storage and make
    /// a verbose output or current user.
    ///
    /// </summary>
    /// <param name="str"></param>
    let send (str: string) : unit = messages.Add str

    let fromParentMetadata () =
        let parent = typeof<FlowerManager>
        let version = parent.GetCustomAttribute<FlowerVersionContractAttribute>()

        Version(version.MajorVersion, version.MinorVersion, version.BuildVersion)

    let mutable parentVersion = Version()
    do parentVersion <- fromParentMetadata ()

    [<CompiledName "GetContract">]
    member public this.getContract() = parentVersion |> string

    [<CompiledName "ActivateAllAsync">]
    member this.activateAllAsync() =
        task {
            let pluginsPath = Path.Combine(AppContext.BaseDirectory, "Plugins")

            if not (Directory.Exists pluginsPath) then
                send "Load Error: /Plugins subdirectory is missing!"
                return ()

            let! assemblies =
                Directory.EnumerateFiles(pluginsPath, "*.dll", SearchOption.AllDirectories)
                |> Seq.map (fun path ->
                    task {
                        try
                            return Some(Assembly.LoadFrom(path))
                        with ex ->
                            send $"Load error: {Path.GetFileName(path)}: {ex.Message}"
                            return None
                    })
                |> Task.WhenAll

            let parentType = typeof<IFlower>

            let newFlowers =
                assemblies
                |> Seq.collect (fun asm ->
                    match asm with
                    | Some a -> try a.GetTypes() with _ -> [||] // <-- skill issue
                    | None -> [||])
                |> Seq.filter (fun t -> t.IsClass && not t.IsAbstract && t.IsAssignableTo(parentType))
                |> Seq.choose (fun t ->
                    // Nullable container requires to have a 'T default constructor...
                    let contract = t.GetCustomAttribute<FlowerVersionContractAttribute>()
                    
                    match isNull contract with
                    | true ->
                        send $"Version Error: {t.Name} version is missing"
                        None
                    | false -> 
                    
                    if contract.MajorVersion <> parentVersion.Major then
                        send $"Version Error: {t.Name} has v.{contract.MajorVersion}.x, Expected v.{parentVersion.Major}!"
                        None
                    else
                        if contract.MinorVersion <> parentVersion.Minor then
                            send $"Version Warning: {t.Name} ({contract.MajorVersion}.{contract.MinorVersion}.{contract.BuildVersion}) differs with ({parentVersion})!"

                        try
                            let instance = Activator.CreateInstance(t) :?> IFlower
                            let kindAttr = t.GetCustomAttribute<FlowerAttribute>()

                            let version =
                                Version(contract.MajorVersion, contract.MinorVersion, contract.BuildVersion)
                            
                            let entry =
                                FlowerBinding.getEntryMethodInfo (instance.GetType())

                            let parameters =
                                FlowerBinding.buildParameters entry
                            
                            Some
                                { instance = instance
                                  kind = kindAttr.Target
                                  version = version
                                  extension = kindAttr.Extension
                                  parameters = parameters
                                  converters = FlowerBinding.buildConverters instance
                                  onRenderError = send }
                        with ex ->
                            send $"Activation Error: {t.Name}: {ex.Message}"
                            None)

            flowers.Clear()
            flowers.AddRange(newFlowers)
            send $"Done! Proceed {flowers.Count} entries."
            return ()
        }

    /// <summary>
    /// Pointer to storage of all loaded
    /// and initialized (activated)
    /// sunflower plugins interfaces
    /// </summary>
    member public this.LoadedFlowers = List flowers

    member public this.Messages = List messages

    /// <summary>
    /// Clears all kernel messages (e.g. when opening a new project/file).
    /// </summary>
    member this.clearMessages() =
        messages.Clear()

    /// <summary>
    /// Resolves the entry-point arguments against the context and invokes the
    /// flower's CreateAsync reflectively. Errors are captured into the kernel
    /// message log and never crash the whole run.
    /// </summary>
    member private this.invokeAsync(fd: FlowerData, ctx: FlowerContext, overrides: Map<string, obj>) =
        task {
            try
                let entry = FlowerBinding.getEntryMethodInfo (fd.instance.GetType())
                let args = fd.parameters |> Array.map (FlowerBinding.resolve ctx overrides)
                let result = entry.Invoke(fd.instance, args)

                match result with
                | :? Task as t -> do! t
                | _ -> ()
            with ex ->
                send $"Flower Error: {fd.instance.Name}: {ex.Message}"
        }

    /// <summary>
    /// Runs every loaded flower against an explicit context.
    /// </summary>
    [<CompiledName "InitializeAllWithContextAsync">]
    member this.initializeAllWithContextAsync(ctx: FlowerContext) =
        task {
            let compatible = flowers |> Seq.toList

            if compatible.IsEmpty then
                send "Load Error: No such flowers!"
                return ()

            let tasks: Task<unit>[] =
                compatible
                |> Seq.map (fun fd -> this.invokeAsync(fd, ctx, Map.empty))
                |> Seq.toArray

            let! _ = Task.WhenAll(tasks)

            return ()
        }

    /// <summary>
    /// Recalls a single plugin by name against an explicit context.
    /// </summary>
    [<CompiledName "CallWithContextAsync">]
    member this.callWithContextAsync(name: string, ctx: FlowerContext) =
        task {
            match flowers |> Seq.tryFind (fun s -> s.instance.Name = name) with
            | None -> send "Load Error: Name mismatch!"
            | Some c -> do! this.invokeAsync(c, ctx, Map.empty)
        }

    /// <summary>
    /// Runs a single named flower with explicit positional argument values,
    /// bound against an explicit context. This is the seam the client input
    /// dialog will bind to.
    /// </summary>
    [<CompiledName "CallWithArgsAsync">]
    member this.callWithArgsAsync(name: string, ctx: FlowerContext, values: obj[]) =
        task {
            match flowers |> Seq.tryFind (fun s -> s.instance.Name = name) with
            | None -> send "Load Error: Name mismatch!"
            | Some c ->
                let overrides =
                    c.parameters
                    |> Array.mapi (fun i p ->
                        let v = if i < values.Length then values[i] else null
                        p.name, v)
                    |> Array.filter (fun (_, v) -> not (isNull v))
                    |> Map.ofArray

                do! this.invokeAsync(c, ctx, overrides)
        }
    /// <summary>
    /// Makes temporary instance for manager
    /// </summary>
    [<CompiledName "CreateInstance">]
    static member public createInstance() : FlowerManager = FlowerManager()