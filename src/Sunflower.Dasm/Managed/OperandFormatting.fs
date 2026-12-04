module Sunflower.Dasm.Managed.OperandFormatting

open Sunflower.Dasm

let private formatImm (v: uint64) (size: int) =
    match size with
    | 1 -> $"0x%02X{v &&& 0xFFUL}"
    | 2 -> $"0x%04X{v &&& 0xFFFFUL}"
    | 4 -> $"0x%08X{v &&& 0xFFFFFFFFUL}"
    | 8 -> $"0x%016X{v}"
    | _ -> $"0x%X{v}"

let format (arch: IsaType) (instrOffset: int) (op: Operand) : string =
    let ipMask =
        match arch with
        | IsaType.Amd64 -> -1L
        | IsaType.I386 | IsaType.I386Protected
        | IsaType.I686 | IsaType.I686Protected -> 0xFFFFFFFFL
        | _ -> 0xFFFFL

    let hexWidth (bytes: int) = bytes * 2

    match op with
    | Register (name, _) -> name
    | Immediate (v, signed, w) ->
        if signed && v <> 0UL then $"-0x%X{v}"
        else sprintf "0x%0*X" (hexWidth w) v
    | Relative (off, w) ->
        let abs = (int64 instrOffset + off) &&& ipMask
        match arch with
        | IsaType.Amd64 -> $"0x%016X{abs}"
        | IsaType.I386 | IsaType.I386Protected
        | IsaType.I686 | IsaType.I686Protected -> $"0x%08X{abs}"
        | _ -> $"0x%04X{abs}"
    | Absolute (a, w) ->
        sprintf "[0x%0*X]" (hexWidth w) (a &&& (if w >= 8 then System.UInt64.MaxValue else (1UL <<< (w*8)) - 1UL))
    | Memory m -> m.RawText
    | FarPointer (seg, off, width) ->
        let offStr = sprintf "0x%0*X" (hexWidth width) (off &&& (if width >= 8 then System.UInt64.MaxValue else (1UL <<< (width * 8)) - 1UL))
        $"0x%04X{seg}:%s{offStr}"
    | Condition c -> c
    | Raw s -> s

[<CompiledName "FormatOperand">]
let public formatOperand (arch: IsaType) (instrOffset: int) (op: ManagedOperand) : string =
    match ManagedConversion.tryToFuncOperand op with
    | Some fshOp -> format arch instrOffset fshOp
    | None -> op.ToString()

