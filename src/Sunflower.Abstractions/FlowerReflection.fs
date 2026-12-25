namespace Sunflower.Abstractions

open System
open System.Collections.Generic
open System.Data
open System.Globalization
open System.Linq
open System.Numerics
open System.Reflection
open System.Text
open Sunflower.Abstraction
open Sunflower.Abstractions

module FlowerReflection =
    // CoffeeLake 2025-*
    //
    // Module represents API for deserializing safe types
    // to DataTable objects through standard .NET reflection
    //
    // Sunflower datatypes declared like machine word sizes
    // All strings I see like by-value types. Not LPCSTR LPSTR and any ULONG pointer types
    //      :1 | BYTE   | byte/sbyte   |
    //      :2 | WORD   | UInt16/Int16 |
    //      :4 | DWORD  | UInt32/Int32 |
    //      :8 | QWORD  | UInt64/Int64 |
    //      :s |        | String       | Any type of string (e.g. NET String)
    //      :s_| BYTE[] | Char[]       | NON-Terminated ASCII string
    //      :sz| BYTE[] | Char[]       | Terminated ASCII String
    //      :ps| BYTE[] | Byte[]       | Pascal String
    //      :bs| WORD[] | String       | Binary String [OR] UTF-16 .NET String
    //      :ws| WORD[] | UInt16[]     | Unicode (wide)String (wchar_t/WCHAR)
    //      :f | BYTE   | Boolean      | Flag
    //      :dt|        | DateTime     | COR DateTime container or raw timestamp
    //      :t |        | struct/class | Complex unknown object (meant "type")
    //
    // Column (type) declaration:
    //      FlowerReport.ForColumn("lpExternalTable", typeof(int)) -> "lpExternalTable:4"

    /// <summary>
    /// My integer numbers wizard
    /// Tries return a string of formatter number in any base given
    /// Based bases (:D) are writing in the prefix form, the custom (e.g. base := 3)
    /// are will be written in the postfix form:
    ///
    /// <code>
    /// (B)N : (3)010, (20)C00JAC etc.
    /// </code>
    /// </summary>
    let private formatArbitraryBase<'I when 'I :> IBinaryInteger<'I>> (value: 'I) (numberBase: uint) =
        if numberBase < 2u || numberBase > 36u then
            invalidArg (nameof numberBase) "Base must be between 2 and 36."

        let alphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ"
        let radix = 'I.CreateChecked(numberBase)

        if 'I.IsZero value then
            "0"
        else
            let isNegative = 'I.IsNegative value
            let mutable current = if isNegative then -value else value
            let mutable chars = []

            while not ('I.IsZero current) do
                let pack = 'I.DivRem(current, radix)
                let quotient, remainder = pack.ToTuple()

                chars <- alphabet[Convert.ToInt32(remainder)] :: chars
                current <- quotient

            let digits = $"({numberBase})" + String(List.toArray chars)

            if isNegative then "-" + digits else digits

    let private formatBinaryInteger<'I when 'I :> IBinaryInteger<'I>> (numberBase: uint) (anyNumber: 'I) =
        let hexWidth = anyNumber.GetByteCount() * 2

        match numberBase with
        | 2u ->
            let binWidth = hexWidth * 4
            "0b" + anyNumber.ToString($"B{binWidth}", CultureInfo.InvariantCulture)
        | 10u -> anyNumber.ToString("D", CultureInfo.InvariantCulture)
        | 16u -> "0x" + anyNumber.ToString($"X{hexWidth}", CultureInfo.InvariantCulture)
        | 8u -> "0o" + formatArbitraryBase anyNumber 8u
        | other -> formatArbitraryBase anyNumber other

    /// <summary>
    /// Accepts only types by value. Throws exceptions.
    /// Uses standard .NET reflection for types deserialization.
    ///
    /// <exception cref="InvalidArgumentException"> Object requests numeric base out of [2; 36] bounds </exception>
    /// </summary>
    [<CompiledName "DictionaryDataTable">]
    let dictionaryDataTable<'TSafe> (inst: 'TSafe) : DataTable =
        let dt = new DataTable()
        dt.Columns.Add("Key", typeof<string>) |> ignore
        dt.Columns.Add("Value", typeof<string>) |> ignore

        let typ = typeof<'TSafe>

        let properties =
            typ.GetProperties(BindingFlags.Public ||| BindingFlags.Instance)
            |> Seq.filter (fun e -> e.GetCustomAttributes<SilentAttribute>().Count() = 0)

        let fields =
            typ.GetFields(BindingFlags.Public ||| BindingFlags.Instance)
            |> Seq.filter (fun f -> f.GetCustomAttributes<SilentAttribute>().Count() = 0)

        let getTypeEnum (t: Type) =
            match t with // guards and generics
            | _ when t = typeof<Byte> -> FlowerType.U1
            | _ when t = typeof<SByte> -> FlowerType.U1
            | _ when t = typeof<Int16> -> FlowerType.U2
            | _ when t = typeof<UInt16> -> FlowerType.U2
            | _ when t = typeof<UInt32> -> FlowerType.U4
            | _ when t = typeof<Int32> -> FlowerType.U4
            | _ when t = typeof<Int64> -> FlowerType.U8
            | _ when t = typeof<UInt64> -> FlowerType.U8
            | _ when t = typeof<bool> -> FlowerType.Flag
            | _ when t = typeof<Char[]> -> FlowerType.CStr
            | _ when t = typeof<Byte[]> -> FlowerType.PascalStr
            | _ when t = typeof<UInt16[]> -> FlowerType.WStr
            | _ when t = typeof<string> -> FlowerType.AnyStr
            | _ when t = typeof<DateTime> -> FlowerType.AnyStr
            | _ -> FlowerType.AnyStr

        let getValueString (value: obj) (metadata: MemberInfo) =
            let numberBase =
                metadata.GetCustomAttribute<IntegerBaseAttribute>() // redirect metadata
                |> Option.ofObj
                |> Option.map _.Base
                |> Option.defaultValue 16u

            match value with
            | :? byte as v -> formatBinaryInteger numberBase v
            | :? sbyte as v -> formatBinaryInteger numberBase v
            | :? int16 as v -> formatBinaryInteger numberBase v
            | :? uint16 as v -> formatBinaryInteger numberBase v
            | :? int as v -> formatBinaryInteger numberBase v
            | :? uint32 as v -> formatBinaryInteger numberBase v
            | :? int64 as v -> formatBinaryInteger numberBase v
            | :? uint64 as v -> formatBinaryInteger numberBase v
            | :? Int128 as v -> formatBinaryInteger numberBase v
            | :? UInt128 as v -> formatBinaryInteger numberBase v
            | :? nativeint as v -> formatBinaryInteger numberBase v
            | :? unativeint as v -> formatBinaryInteger numberBase v
            | :? BigInteger as v -> formatBinaryInteger numberBase v
            | :? DateTime as dt -> dt.ToString("yyyy-MM-dd HH:mm:ss")
            | :? array<Char> as sz ->
                let str = sz |> String |> FlowerReport.safeString
                $"`{str}`"
            | :? array<Byte> as ps ->
                let str = ps |> Encoding.ASCII.GetString |> FlowerReport.safeString
                $"`{str}`"
            | _ -> value.ToString()

        for prop in properties do
            if prop.CanRead then
                try
                    let value = prop.GetValue(inst)
                    let flt = getTypeEnum prop.PropertyType
                    let typeStr = FlowerReport.forColumnFl (prop.Name, flt)
                    dt.Rows.Add(typeStr, getValueString value prop) |> ignore
                with ex ->
                    dt.Rows.Add(prop.Name, $"Error: {ex.Message}") |> ignore

        for field in fields do
            try
                let value = field.GetValue(inst)
                let flt = getTypeEnum field.FieldType
                let typeStr = FlowerReport.forColumnFl (field.Name, flt)
                dt.Rows.Add(typeStr, getValueString value field) |> ignore
            with ex ->
                dt.Rows.Add(field.Name, $"Error: {ex.Message}") |> ignore

        dt

    /// <summary>
    /// Trait #1: Function iterates list of ONLY ONE typed-object
    /// and ignores casting from abstract-classes.
    ///
    /// Trait #2: Target Class must be Data-class or model.
    ///
    /// YOU MUST REMEMBER IT LIKE YOUR NAME.
    /// </summary>
    /// <param name="items">COR List of objects saved after deserialization</param>
    [<CompiledName "ListToDataTable">]
    let listToDataTable<'T> (items: IEnumerable<'T>) : DataTable =
        let getValueString (value: obj) =
            let numberBase =
                value.GetType().GetCustomAttribute<IntegerBaseAttribute>()
                |> Option.ofObj
                |> Option.map _.Base
                |> Option.defaultValue 16u

            match value with
            | :? byte as v -> formatBinaryInteger numberBase v
            | :? sbyte as v -> formatBinaryInteger numberBase v
            | :? int16 as v -> formatBinaryInteger numberBase v
            | :? uint16 as v -> formatBinaryInteger numberBase v
            | :? int as v -> formatBinaryInteger numberBase v
            | :? uint32 as v -> formatBinaryInteger numberBase v
            | :? int64 as v -> formatBinaryInteger numberBase v
            | :? uint64 as v -> formatBinaryInteger numberBase v
            | :? Int128 as v -> formatBinaryInteger numberBase v
            | :? UInt128 as v -> formatBinaryInteger numberBase v
            | :? nativeint as v -> formatBinaryInteger numberBase v
            | :? unativeint as v -> formatBinaryInteger numberBase v
            | :? BigInteger as v -> formatBinaryInteger numberBase v
            | :? DateTime as dt -> dt.ToString("yyyy-MM-dd HH:mm:ss")
            | :? String as str -> str |> FlowerReport.safeString
            | :? array<Char> as sz ->
                let str = sz |> String |> FlowerReport.safeString
                $"`{str}`"
            | :? array<Byte> as ps ->
                let str = ps |> Encoding.ASCII.GetString |> FlowerReport.safeString
                $"`{str}`"
            | _ -> $"{value}"

        let dt = new DataTable($"serialized${typeof<'T>}")
        let itemType = typeof<'T>

        let underlyingType (t: Type) =
            if t.IsGenericType && t.GetGenericTypeDefinition() = typedefof<Option<_>> then
                t.GetGenericArguments()[0]
            else
                t

        // First item columns construct
        let firstItem =
            if items <> null then
                Some(items.GetEnumerator().MoveNext())
            else
                None

        match firstItem with
        | Some _ ->
            let properties =
                itemType.GetProperties(BindingFlags.Public ||| BindingFlags.Instance)
                |> Seq.filter (fun p -> p.GetCustomAttributes<SilentAttribute>().ToArray().Length = 0)
                |> Seq.filter _.CanRead
                |> Seq.toArray

            let fields =
                itemType.GetFields(BindingFlags.Public ||| BindingFlags.Instance)
                |> Seq.filter (fun x -> x.GetCustomAttributes<SilentAttribute>().ToArray().Length = 0)

            let propColumns =
                [| for p in properties -> p.Name, FlowerReport.forColumn (p.Name, p.PropertyType) |]
                |> dict

            let fieldColumns =
                [| for f in fields -> f.Name, FlowerReport.forColumn (f.Name, f.FieldType) |]
                |> dict

            for prop in properties do
                dt.Columns.Add(FlowerReport.forColumn (prop.Name, prop.PropertyType)) |> ignore

            for field in fields do
                dt.Columns.Add(FlowerReport.forColumn (field.Name, field.FieldType)) |> ignore

            dt.Columns.Add("#", typeof<int>) |> ignore

            items
            |> Seq.iteri (fun index item ->
                let row = dt.NewRow()

                for prop in properties do
                    try
                        let value = prop.GetValue(item)
                        row[propColumns[prop.Name]] <- getValueString value
                    with ex ->
                        row[propColumns[prop.Name]] <- DBNull.Value
                        printfn $"Error reading property %s{prop.Name}: %s{ex.Message}"

                for field in fields do
                    try
                        let value = field.GetValue(item)
                        row[fieldColumns[field.Name]] <- getValueString value
                    with ex ->
                        row[fieldColumns[field.Name]] <- DBNull.Value
                        printfn $"Error reading field %s{field.Name}: %s{ex.Message}"

                row["#"] <- index
                dt.Rows.Add(row))
        | None ->
            let properties =
                itemType.GetProperties(BindingFlags.Public ||| BindingFlags.Instance)
                |> Array.filter _.CanRead

            let fields = itemType.GetFields(BindingFlags.Public ||| BindingFlags.Instance)

            for prop in properties do
                let columnType = underlyingType prop.PropertyType
                dt.Columns.Add(prop.Name, columnType) |> ignore

            for field in fields do
                let columnType = underlyingType field.FieldType
                dt.Columns.Add(field.Name, columnType) |> ignore

            dt.Columns.Add("#", typeof<int>) |> ignore

        dt
