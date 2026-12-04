//
// CoffeeLake (C) 2026-*
// This module represents a "Factory Method", (so sad to see it in functional language)
// to provide a full supported functional of this assembly.
//
// @local_machine: atvlg
// @creator: atolstopyatov2017@vk.com
//
namespace Sunflower.Dasm

open System
open System.IO
open Sunflower.Dasm.Intel.Core

///
/// F# disassembler API
///
/// Can be used by various plugins/extensions to translate
/// bytes segment into list of common descriptors.
///
/// Despite the fact that, various disassemblers in this assembly
/// uses various terms and parts of dest architecture specification,
/// many CPU modules are executing once task and instruction descriptors might be
/// described more general.
/// For example, all known architectures implements jump mechanics to control
/// conditional executing or have power-control instructions (halt or pause).
///
/// The Instruction descriptor was built to use everywhere instead of
/// raw text to comfort flow control or stack pointer analysis.
///
module FlowerDasm =
    let private toIx86IsaType (arch: IsaType) : Ix86IsaType =
        match arch with
        | IsaType.I186
        | IsaType.I286 -> Ix86IsaType.I186
        | IsaType.I286Protected -> Ix86IsaType.I286
        | IsaType.I386
        | IsaType.I386Protected -> Ix86IsaType.I386
        | IsaType.I686
        | IsaType.I686Protected -> Ix86IsaType.I686
        | IsaType.Amd64 -> Ix86IsaType.AMD64
        | IsaType.Aarch32
        | IsaType.Aarch64 -> failwith "Aarch64 not included into x86 disassembler module"
        | _ -> failwith "Unknown architecture"

    let private getIntelBackendStateWith
        (opcodeMapPath: string)
        (flowControlMapPath: string option)
        (arch: IsaType)
        : Ix86DecoderState =
        Ix86Decoder.create opcodeMapPath flowControlMapPath (toIx86IsaType arch)


    let private getIntelBackendState (flowControlMapPath: Option<string>) (arch: IsaType) : Ix86DecoderState =
        let opcodeMapPath =
            match arch with
            | IsaType.I186 -> Path.Combine(AppContext.BaseDirectory, "Intel", "opcodes186.json")
            | IsaType.I286Protected
            | IsaType.I286 -> Path.Combine(AppContext.BaseDirectory, "Intel", "opcodes286.json")
            | IsaType.I386Protected
            | IsaType.I386 -> Path.Combine(AppContext.BaseDirectory, "Intel", "opcodes386.json")
            | IsaType.I686
            | IsaType.I686Protected -> Path.Combine(AppContext.BaseDirectory, "Intel", "opcodes686.json")
            | IsaType.Amd64 -> Path.Combine(AppContext.BaseDirectory, "Intel", "opcodes8664.json")
            | _ ->
                FileNotFoundException "Unregistered opcode map. Try \"decode...With\" method"
                |> raise

        getIntelBackendStateWith opcodeMapPath flowControlMapPath arch

    /// <summary>
    /// Linear decode bytes array using custom opcode map and
    /// flow control setup map.
    ///
    /// Flow control map changes the default settings for software interrupts
    /// or a system call instructions.
    ///
    /// Example: Translated instruction block with included interrupt map
    ///
    /// <code>
    /// MOV AH 0x09   ; 0xOFFSET
    /// INT 0x21      ; 0xOFFSET Display String
    /// MOV AX 0x4C01 ; 0xOFFSET
    /// INT 0x21      ; 0xOFFSET Terminate Program
    /// </code>
    ///
    /// Translated instruction block without including interrupt map
    ///
    /// <code>
    /// MOV AH 0x09  ; 0xOFFSET
    /// INT 0x21     ; 0xOFFSET
    /// DB 0x...
    /// DB 0x014C     ; 0xOFFSET data
    /// DB 0x21      ; 0xOFFSET data
    /// </code>
    /// </summary>
    let runLinearWith
        (opcodeMapPath: string)
        (apiMapPath: string)
        (arch: IsaType)
        (bytes: byte[])
        : InstructionDescriptor[] =
        match arch with
        | IsaType.I186
        | IsaType.I286
        | IsaType.I286Protected
        | IsaType.I386
        | IsaType.I386Protected
        | IsaType.I686
        | IsaType.I686Protected
        | IsaType.Amd64 ->
            let state = getIntelBackendStateWith opcodeMapPath (Some apiMapPath) arch

            Ix86Decoder.runLinearStructured state bytes
            |> List.map Ix86Translator.translate
            |> List.toArray
        | IsaType.Aarch32
        | IsaType.Aarch64 -> NotSupportedException "Aarch64 decoder is not yet implemented" |> raise
        | _ -> ArgumentOutOfRangeException() |> raise

    /// <summary>
    /// Recursive descent (single level) decode bytes array using custom opcode map and
    /// flow control setup map. Single Recursive Descent uses to
    /// follow unconditional/conditional branches.
    /// Example is presented in x86 .intel_syntax_no_prefix because I know it better :D
    ///
    /// Linear descent translates unconditional jump as it presented in the bytes array
    /// <code>
    /// 0x0000:
    ///     CALL 0x0006  ; 0x0000 E8 06 00 00 00
    ///     JMP 0x22     ; 0x0005 EA 00 22 00 00
    ///     NOP          ; 0x000A 90 ; &lt;-- unreachable code or compiler paddings
    ///     NOP          ; 0x000B 90
    /// ...
    /// </code>
    ///
    /// So recursive descent looks at the short segment (byte array) offsets
    /// and translates this instruction block like this:
    ///
    /// <code>
    /// 0x0000:
    ///     CALL 0x0006 ; 0x0000 E8 00 06 00 00
    ///     JMP 0x22    ; 0x0005 EA 00 22 00 00
    /// __0x0022: ; &lt;-- No compiler artifacts because of unconditional branch was read
    ///     ; Instruction Block in the byte array
    /// ; &lt;-- returned to previous control flow
    /// p_0x0006:
    ///     ; Another Instruction Block in the byte array
    ///     RETN     ; 0x... C3
    /// </code>
    /// But the next branches which translates by proceed branches are will be ignored.
    ///
    /// Flow control map changes the default settings for software interrupts
    /// or a system call instructions.
    ///
    /// Example: Translated instruction block with included interrupt map
    ///
    /// <code>
    /// MOV AH 0x09   ; 0xOFFSET
    /// INT 0x21      ; 0xOFFSET Display String
    /// MOV AX 0x4C01 ; 0xOFFSET
    /// INT 0x21      ; 0xOFFSET Terminate Program
    /// </code>
    ///
    /// Translated instruction block without including interrupt map
    ///
    /// <code>
    /// MOV AH 0x09  ; 0xOFFSET
    /// INT 0x21     ; 0xOFFSET
    /// DB 0x...
    /// DB 0x014C    ; 0xOFFSET data
    /// DB 0x21      ; 0xOFFSET data
    /// </code>
    /// </summary>
    let runRecursiveWith
        (opcodeMapPath: string)
        (apiMapPath: string)
        (arch: IsaType)
        (entryPoints: int[])
        (bytes: byte[])
        : InstructionDescriptor[] =
        match arch with
        | IsaType.I186
        | IsaType.I286
        | IsaType.I286Protected
        | IsaType.I386
        | IsaType.I386Protected
        | IsaType.I686
        | IsaType.I686Protected
        | IsaType.Amd64 ->
            let state = getIntelBackendStateWith opcodeMapPath (Some apiMapPath) arch
            let instructions, _, _ = Ix86Decoder.runRecursive state bytes entryPoints

            instructions |> List.map Ix86Translator.translate |> List.toArray
        | IsaType.Aarch32
        | IsaType.Aarch64 -> NotSupportedException "Aarch64 decoder is not yet implemented" |> raise
        | _ -> ArgumentOutOfRangeException() |> raise

    /// <summary>
    /// Disassembled single instruction by offset in the byte array
    /// </summary>
    let getInstructionDescriptorWithAt
        (opcodeMapPath: string)
        (apiMapPath: string)
        (arch: IsaType)
        (bytes: byte[])
        (offset: int)
        : InstructionDescriptor option =
        match arch with
        | IsaType.I186
        | IsaType.I286
        | IsaType.I286Protected
        | IsaType.I386
        | IsaType.I386Protected
        | IsaType.I686
        | IsaType.I686Protected
        | IsaType.Amd64 ->
            let state = getIntelBackendStateWith opcodeMapPath (Some apiMapPath) arch

            Ix86Decoder.decodeInstruction state bytes offset
            |> Option.map Ix86Translator.translate
        | IsaType.Aarch32
        | IsaType.Aarch64 -> NotSupportedException "Aarch64 decoder is not yet implemented" |> raise
        | _ ->
            ArgumentOutOfRangeException("Unknown ISA ID has given. Operation aborted")
            |> raise

    /// <summary>
    /// Linear decode bytes array using custom opcode map and
    /// flow control setup map.
    ///
    /// Flow control map changes the default settings for software interrupts
    /// or a system call instructions.
    ///
    /// Example: Translated instruction block with included interrupt map
    ///
    /// <code>
    /// MOV AH 0x09   ; 0xOFFSET
    /// INT 0x21      ; 0xOFFSET Display String
    /// MOV AX 0x4C01 ; 0xOFFSET
    /// INT 0x21      ; 0xOFFSET Terminate Program
    /// </code>
    ///
    /// Translated instruction block without including interrupt map
    ///
    /// <code>
    /// MOV AH 0x09  ; 0xOFFSET
    /// INT 0x21     ; 0xOFFSET
    /// DB 0x...
    /// DB 0x014C     ; 0xOFFSET data
    /// DB 0x21      ; 0xOFFSET data
    /// </code>
    /// </summary>
    let runLinear (arch: IsaType) (apiMapPath: string option) (bytes: byte[]) : InstructionDescriptor[] =
        match arch with
        | IsaType.I186
        | IsaType.I286
        | IsaType.I286Protected
        | IsaType.I386
        | IsaType.I386Protected
        | IsaType.I686
        | IsaType.I686Protected
        | IsaType.Amd64 ->
            let state = getIntelBackendState apiMapPath arch

            Ix86Decoder.runLinearStructured state bytes
            |> List.map Ix86Translator.translate
            |> List.toArray
        | IsaType.Aarch32
        | IsaType.Aarch64 -> NotSupportedException "Aarch64 decoder is not yet implemented" |> raise
        | _ -> ArgumentOutOfRangeException() |> raise

    /// <summary>
    /// Recursive descent (single level) decode bytes array using custom opcode map and
    /// flow control setup map. Single Recursive Descent uses to
    /// follow unconditional/conditional branches.
    /// Example is presented in x86 .intel_syntax_no_prefix because I know it better :D
    ///
    /// Linear descent translates unconditional jump as it presented in the bytes array
    /// <code>
    /// 0x0000:
    ///     CALL 0x0006  ; 0x0000 E8 06 00 00 00
    ///     JMP 0x22     ; 0x0005 EA 00 22 00 00
    ///     NOP          ; 0x000A 90 ; &lt;-- unreachable code or compiler paddings
    ///     NOP          ; 0x000B 90
    /// ...
    /// </code>
    ///
    /// So recursive descent looks at the short segment (byte array) offsets
    /// and translates this instruction block like this:
    ///
    /// <code>
    /// 0x0000:
    ///     CALL 0x0006 ; 0x0000 E8 00 06 00 00
    ///     JMP 0x22    ; 0x0005 EA 00 22 00 00
    /// __0x0022: ; &lt;-- No compiler artifacts because of unconditional branch was read
    ///     ; Instruction Block in the byte array
    /// ; &lt;-- returned to previous control flow
    /// p_0x0006:
    ///     ; Another Instruction Block in the byte array
    ///     RETN     ; 0x... C3
    /// </code>
    /// But the next branches which translates by proceed branches are will be ignored.
    ///
    /// Flow control map changes the default settings for software interrupts
    /// or a system call instructions.
    ///
    /// Example: Translated instruction block with included interrupt map
    ///
    /// <code>
    /// MOV AH 0x09   ; 0xOFFSET
    /// INT 0x21      ; 0xOFFSET Display String
    /// MOV AX 0x4C01 ; 0xOFFSET
    /// INT 0x21      ; 0xOFFSET Terminate Program
    /// </code>
    ///
    /// Translated instruction block without including interrupt map
    ///
    /// <code>
    /// MOV AH 0x09  ; 0xOFFSET
    /// INT 0x21     ; 0xOFFSET
    /// DB 0x...
    /// DB 0x014C    ; 0xOFFSET data
    /// DB 0x21      ; 0xOFFSET data
    /// </code>
    /// </summary>
    let runRecursive
        (apiMapPath: string)
        (arch: IsaType)
        (entryPoints: int[])
        (bytes: byte[])
        : InstructionDescriptor[] =
        match arch with
        | IsaType.I186
        | IsaType.I286
        | IsaType.I286Protected
        | IsaType.I386
        | IsaType.I386Protected
        | IsaType.I686
        | IsaType.I686Protected
        | IsaType.Amd64 ->
            let state = getIntelBackendState (Some apiMapPath) arch
            let instructions, _, _ = Ix86Decoder.runRecursive state bytes entryPoints

            instructions |> List.map Ix86Translator.translate |> List.toArray
        | IsaType.Aarch32
        | IsaType.Aarch64 -> NotSupportedException "Aarch64 decoder is not yet implemented" |> raise
        | _ -> ArgumentOutOfRangeException() |> raise
