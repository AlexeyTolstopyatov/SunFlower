namespace Sunflower.Dasm

type FlowControl =
    /// Based instruction (fall-through)
    | Normal
    /// Conditional jump taken-target or fall-through
    | Conditional
    /// Unconditional jump only taken-target, without fall-through
    | Branch
    /// call-target and fall-through after return
    | Call
    /// Return from a subroutine. Unpredictable target
    | Return
    /// Interrupt or system call
    | Syscall
    /// Stop / breakpoint / undefined
    | Trap

and MemoryReference =
    { RawText: string
      Base: string option
      Index: string option
      Scale: int
      Displacement: int64
      Segment: string option
      Width: int }

type TargetReference =
    /// Absolute address on the image address space
    | DirectAddress of uint64
    /// Target in reg resolves using data flow
    | RegisterValue of regName: string
    /// Target in memory resolves with stack pointer analysis
    | MemoryValue of MemoryReference
    /// Jump table / switch
    | JumpTable of tableAddress: uint64 option
    /// Segment-Segment pointer
    | FarAddress of segment: uint16 * offset: uint64 * width: int

type Operand =
    | Register of name: string * width: int
    | Immediate of value: uint64 * signed: bool * width: int
    | Relative of offset: int64 * width: int
    | Absolute of addr: uint64 * width: int
    | Memory of MemoryReference
    | FarPointer of segment: uint16 * offset: uint64 * width: int
    | Condition of code: string // ARM64 cond, Intel cc
    | Raw of text: string // fallback

type OperandPlacement =
    { Operand: Operand
      BytesOffset: int
      BytesLength: int }

type ArchMetadata =
    | Intel of IntelMeta
    | Arm64 of Arm64Meta
    | NotPresent

and IntelMeta =
    {
      // Prefixes: PrefixState
      IsFar: bool
      OpcodeBytes: byte[]
      ModRm: byte option }

and Arm64Meta =
    { Condition: string option  // B.cond / CSEL and something the same.
    // developed
    }


type InstructionDescriptor =
    { Offset: int
      Length: int
      Bytes: byte[]
      Mnemonic: string
      RawMnemonic: string
      Operands: OperandPlacement[]
      Flow: FlowControl
      Targets: TargetReference[]
      Arch: ArchMetadata
      Comment: string option }
