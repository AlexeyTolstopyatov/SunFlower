namespace Sunflower.Dasm.Intel.Core

open System
open Sunflower.Dasm

module internal Ix86Translator =

    let private guessWidth (name: string) : int =
        let n = name.Trim().ToUpperInvariant()

        if n.Length = 0 then
            0
        elif n.StartsWith("ST") then
            80
        elif n[0] = 'R' && n.Length >= 2 && Char.IsDigit(n[1]) then
            64
        elif n.EndsWith("L") && n.Length >= 2 then
            8
        elif n.EndsWith("H") && n.Length = 2 then
            8
        elif n[0] = 'E' then
            32
        elif n.EndsWith("W") && n.Length >= 2 then
            16
        elif n.Length = 2 then
            16
        else
            0

    let private emptyMem (raw: string) : MemoryReference =
        { RawText = raw
          Base = None
          Index = None
          Scale = 0
          Displacement = 0L
          Segment = None
          Width = 0 }

    let private translateOperand (part: Ix86OperandPart) : Operand =
        match part with
        | Reg name          -> Register(name, guessWidth name)
        | Imm(v, w)         -> Immediate(v, false, w)
        | SignedImm(v, w)   -> Immediate(uint64 (abs v), v < 0L, w)
        | Rel(target, w)    -> Relative(int64 target, w)
        | Abs(v, w)         -> Absolute(v, w)
        | Mem s             -> Memory (emptyMem s)
        | Far(seg, off, wid)-> FarPointer(seg, off, wid)
        | Intel.Core.Raw r  -> Raw r

    /// [Ix86DecodedOperand] into [OperandPlacement] cast with byte information saving
    let private translatePlacement (op: Ix86DecodedOperand) : OperandPlacement =
        { Operand     = translateOperand op.Part
          BytesOffset = op.BytesOffset
          BytesLength = op.BytesLength }

    let private translateFlow (flow: Ix86FlowControl) : FlowControl =
        match flow with
        | FallThrough       -> FlowControl.Normal
        | Jump              -> FlowControl.Branch
        | ConditionalJump   -> FlowControl.Conditional
        | Intel.Core.Call   -> FlowControl.Call
        | Intel.Core.Return -> FlowControl.Return
        | IndirectJump      -> FlowControl.Branch
        | IndirectCall      -> FlowControl.Call
        | IndirectJumpFar   -> FlowControl.Branch
        | IndirectCallFar   -> FlowControl.Call
        | SoftwareInterrupt -> FlowControl.Syscall
        | Terminate         -> FlowControl.Trap
        | Halt              -> FlowControl.Trap

    let private extractTargets (instr: Ix86DecodedInstruction) : TargetReference[] =
        match instr.Flow with
        | Jump | Intel.Core.Call | ConditionalJump ->
            instr.Targets |> List.map (fun t -> DirectAddress (uint64 t)) |> List.toArray
        | IndirectJump | IndirectCall ->
            instr.Operands
            |> Array.tryFind (fun op ->
                match op.Part with Reg _ | Mem _ -> true | _ -> false)
            |> Option.map (fun op ->
                match op.Part with
                | Reg r -> RegisterValue r
                | Mem s -> MemoryValue (emptyMem s)
                | _ -> RegisterValue "???")
            |> Option.toArray
        | IndirectJumpFar | IndirectCallFar ->
            instr.Operands
            |> Array.tryFind (fun op -> match op.Part with Mem _ -> true | _ -> false)
            |> Option.map (fun op ->
                match op.Part with
                | Mem s -> MemoryValue (emptyMem s)
                | _ -> MemoryValue (emptyMem "???"))
            |> Option.toArray
        | _ -> [||]

    let translate (instr: Ix86DecodedInstruction) : InstructionDescriptor =
        let isFar =
            instr.Flow = IndirectJumpFar || instr.Flow = IndirectCallFar

        { Offset      = instr.Offset
          Length      = instr.Length
          Bytes       = instr.Bytes
          Mnemonic    = instr.Mnemonic
          RawMnemonic = instr.RawMnemonic
          Operands    = instr.Operands |> Array.map translatePlacement
          Flow        = translateFlow instr.Flow
          Targets     = extractTargets instr
          Arch        = Intel { IsFar = isFar; OpcodeBytes = instr.Bytes; ModRm = None }
          Comment     = instr.Comment }