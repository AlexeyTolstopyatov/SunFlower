namespace Sunflower.Dasm

open System
open Sunflower.Dasm
open Sunflower.Dasm.Managed

///
/// Object-Oriented disassembler API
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
/// Common instruction descriptor was built to use everywhere instead of
/// raw text to comfort flow control or stack pointer analysis.
///
module FlowerDasmFactory =
    /// <summary>
    /// Runs linear sweep for given bytes array using registered opcode map and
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
    /// DB 0x014C    ; 0xOFFSET data
    /// DB 0x21      ; 0xOFFSET data
    /// </code>
    /// </summary>
    [<CompiledName "RunLinear">]
    let public runLinear
        (arch: IsaType) (apiMapPath: string) (bytes: byte[]) : ManagedInstructionDescriptor[] =
        let opt = if String.IsNullOrEmpty apiMapPath then
                      None
                  else
                      Some apiMapPath
        FlowerDasm.runLinear arch opt bytes
        |> Array.map ManagedConversion.toManaged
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
    [<CompiledName "RunLinearWith">]
    let public runLinearWith
        (opcodeMapPath: string) (apiMapPath: string)
        (arch: IsaType) (bytes: byte[]) : ManagedInstructionDescriptor[] =
        
        FlowerDasm.runLinearWith opcodeMapPath apiMapPath arch bytes
        |> Array.map ManagedConversion.toManaged
    /// <summary>
    /// Recursive descent (single level) decode bytes array using registered opcode map and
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
    [<CompiledName "RunRecursive">]
    let public runRecursive
        (apiMapPath: string)
        (arch: IsaType)
        (entryPoints: int[])
        (bytes: byte[]) : ManagedInstructionDescriptor[] =
        
        FlowerDasm.runRecursive apiMapPath arch entryPoints bytes
        |> Array.map ManagedConversion.toManaged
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
    [<CompiledName "RunRecursiveWith">]
    let public runRecursiveWith
        (opcodeMapPath: string)
        (apiMapPath: string)
        (arch: IsaType)
        (entryPoints: int[])
        (bytes: byte[]) : ManagedInstructionDescriptor[] =
        
        FlowerDasm.runRecursiveWith opcodeMapPath apiMapPath arch entryPoints bytes
        |> Array.map ManagedConversion.toManaged
    
    [<CompiledName "GetManagedInstructionDescriptorAt">]
    let public getManagedInstructionDescriptorAt
        (opcodeMapPath: string)
        (apiMapPath: string)
        (arch: IsaType)
        (bytes: byte[])
        (offset: int) : ManagedInstructionDescriptor =
        
        match FlowerDasm.getInstructionDescriptorWithAt opcodeMapPath apiMapPath arch bytes offset with
        | Some d -> ManagedConversion.toManaged d
        | None   -> null
    
    [<CompiledName "TryGetManagedInstructionDescriptor">]
    let public tryGetManagedInstructionDescriptor
        (opcodeMapPath: string)
        (apiMapPath: string)
        (arch: IsaType)
        (bytes: byte[])
        (offset: int)
        : struct (bool * ManagedInstructionDescriptor) =
        
        match FlowerDasm.getInstructionDescriptorWithAt opcodeMapPath apiMapPath arch bytes offset with
        | Some d -> struct (true,  ManagedConversion.toManaged d)
        | None   -> struct (false, null)