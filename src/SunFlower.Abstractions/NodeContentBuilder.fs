module Sunflower.Abstractions.NodeContentBuilder

[<CompiledName "InstructionBlock">]
let instructionBlock (startOffset: uint64) (endOffset: uint64)
                     (lines: (uint64 * string)[]) : NodeContent =
    InstructionBlock {| StartOffset = startOffset
                        EndOffset = endOffset
                        Lines = lines |}

[<CompiledName "InformationBlock">]
let informationBlock (title: string) (subtitle: string) (badges: string[]) : NodeContent =
    InformationBlock {| Title = title; Subtitle = subtitle; Badges = badges |}

[<CompiledName "MemoryLayout">]
let memoryLayout (baseAddress: uint64) (header: string)
                 (rows: (string * string * string)[]) : NodeContent =
    MemoryLayout {| BaseAddress = baseAddress; Header = header; Rows = rows |}

[<CompiledName "StackFrame">]
let stackFrame (functionName: string) (spDelta: int)
               (slots: (int * string)[]) : NodeContent =
    StackFrame {| FunctionName = functionName; SpDelta = spDelta; Slots = slots |}
    