module Sunflower.Dasm.Managed.ManagedConversion

open System
open Sunflower.Dasm

let private nullToOption (s: string) : string option =
    if isNull s || s.Length = 0 then None else Some s

let private optionToNull (o: string option) : string =
    match o with Some s -> s | None -> null

let private toManagedFlow (d: FlowControl) =
    match d with
    | Branch -> ManagedFlowControl.Branch
    | Normal -> ManagedFlowControl.Normal
    | Conditional -> ManagedFlowControl.Conditional
    | Call -> ManagedFlowControl.Call
    | Return -> ManagedFlowControl.Return
    | Syscall -> ManagedFlowControl.Syscall
    | Trap -> ManagedFlowControl.Trap


let rec toManagedMemory (m: MemoryReference) : ManagedMemoryReference =
    ManagedMemoryReference(
        RawText      = m.RawText,
        Base         = optionToNull m.Base,
        Index        = optionToNull m.Index,
        Scale        = m.Scale,
        Displacement = m.Displacement,
        Segment      = optionToNull m.Segment,
        Width        = m.Width)

let toManagedOperand (p: OperandPlacement) : ManagedOperand =
    let off = p.BytesOffset
    let len = p.BytesLength
    match p.Operand with
    | Register (name, w)   -> ManagedRegisterOperand(name, w, off, len)          :> ManagedOperand
    | Immediate (v, s, w)  -> ManagedImmediateOperand(v, s, w, off, len)         :> ManagedOperand
    | Relative (o, w)      -> ManagedRelativeOperand(o, w, off, len)             :> ManagedOperand
    | Absolute (a, w)      -> ManagedAbsoluteOperand(a, w, off, len)             :> ManagedOperand
    | Memory m             -> ManagedMemoryOperand(toManagedMemory m, off, len)  :> ManagedOperand
    | FarPointer (s, o, w) -> ManagedFarPointerOperand(s, o, w, off, len)        :> ManagedOperand
    | Condition c          -> ManagedConditionOperand(c, off, len)               :> ManagedOperand
    | Raw r                -> ManagedRawOperand(r, off, len)                     :> ManagedOperand

let toManagedTarget (t: TargetReference) : ManagedTargetReference =
    match t with
    | DirectAddress a          -> ManagedDirectTarget(a)   :> ManagedTargetReference
    | RegisterValue r          -> ManagedRegisterTarget(r) :> ManagedTargetReference
    | MemoryValue m            -> ManagedMemoryTarget(toManagedMemory m) :> ManagedTargetReference
    | JumpTable addr           -> ManagedJumpTableTarget(Nullable<_>()) 
                                  |> fun jtt -> 
                                     match addr with
                                     | Some a -> ManagedJumpTableTarget(Nullable a) :> ManagedTargetReference
                                     | None   -> jtt :> ManagedTargetReference
    | FarAddress (seg, off, w) -> ManagedFarTarget(seg, off, w) :> ManagedTargetReference

let toManagedArch (a: ArchMetadata) : ManagedArchMetadata =
    match a with
    | Intel meta ->
        let modRm = match meta.ModRm with
                    | Some b -> Nullable b
                    | None -> Nullable()
    
        ManagedIntelMeta(meta.IsFar, meta.OpcodeBytes, modRm) :> ManagedArchMetadata
    | Arm64 meta -> ManagedArm64Meta(optionToNull meta.Condition) :> ManagedArchMetadata
    | NotPresent -> ManagedNoArchMeta() :> ManagedArchMetadata

let toManaged (d: InstructionDescriptor) : ManagedInstructionDescriptor =
        ManagedInstructionDescriptor(
            Offset      = d.Offset,
            Length      = d.Length,
            Bytes       = d.Bytes,
            Mnemonic    = d.Mnemonic,
            RawMnemonic = d.RawMnemonic,
            Operands    = (d.Operands |> Array.map toManagedOperand),
            Flow        = (d.Flow |> toManagedFlow),
            Targets     = (d.Targets |> Array.map toManagedTarget),
            Arch        = toManagedArch d.Arch,
            Comment     = match d.Comment with Some c -> c | None -> null)

let toMemory (m: ManagedMemoryReference) : MemoryReference =
    { RawText      = if isNull m.RawText then "" else m.RawText
      Base         = nullToOption m.Base
      Index        = nullToOption m.Index
      Scale        = m.Scale
      Displacement = m.Displacement
      Segment      = nullToOption m.Segment
      Width        = m.Width }
    
let rec tryToFuncOperand (op: ManagedOperand) : Operand option =
    match op with
    | :? ManagedRegisterOperand as r   -> Some (Register (r.Name, r.Width))
    | :? ManagedImmediateOperand as i  -> Some (Immediate (i.Value, i.Signed, i.Width))
    | :? ManagedRelativeOperand as r   -> Some (Relative (r.Offset, r.Width))
    | :? ManagedAbsoluteOperand as a   -> Some (Absolute (a.Address, a.Width))
    | :? ManagedMemoryOperand as m     -> Some (Memory (toMemory m.Memory))
    | :? ManagedFarPointerOperand as f -> Some (FarPointer (f.Segment, f.Offset, f.Width))
    | :? ManagedConditionOperand as c  -> Some (Condition c.Code)
    | :? ManagedRawOperand as r        -> Some (Raw r.Text)
    | _ -> None