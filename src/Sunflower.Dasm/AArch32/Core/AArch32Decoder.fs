namespace Sunflower.Dasm.AArch32.Core

open System
open Sunflower.Dasm

type Arm32ExecutionMode =
    | A32 // 32-bit ARM
    | T32 // 16/32-bit Thumb & Thumb-2

module BitHelpers =
    /// Extract bitfield [hi .. lo] from u32
    let inline bits (hi: int) (lo: int) (word: uint32) : uint32 =
        let mask = (1u <<< (hi - lo + 1)) - 1u
        (word >>> lo) &&& mask

    /// Signed extension u32 -> i64
    let inline signExtend (bitWidth: int) (value: uint32) : int64 =
        let shift = 64 - bitWidth
        (int64 value <<< shift) >>> shift

    /// Active Pattern (|Mask|_|) mask expected word
    let inline (|Mask|_|) (mask: uint32) (expected: uint32) (word: uint32) =
        if (word &&& mask) = expected then Some() else None

module AArch322Decoder =
    open BitHelpers

    let private regNames =
        [| "R0"; "R1"; "R2"; "R3"; "R4"; "R5"; "R6"; "R7"
           "R8"; "R9"; "R10"; "R11"; "R12"; "SP"; "LR"; "PC" |]

    let private condNames =
        [| "EQ"; "NE"; "CS"; "CC"; "MI"; "PL"; "VS"; "VC"
           "HI"; "LS"; "GE"; "LT"; "GT"; "LE"; ""; "NV" |]

    let private regOp (r: uint32) : OperandPlacement =
        { Operand = Register(regNames[int r &&& 0xF], 32)
          BytesOffset = 0
          BytesLength = 0 }

    let private immOp (v: int64) : OperandPlacement =
        { Operand = Immediate(uint64 v, v < 0L, 32)
          BytesOffset = 0
          BytesLength = 0 }

    /// (Cortex-M / ARM7 Thumb)
    let decodeThumb16 (offset: int) (hw: uint16) (bytes: byte[]) : InstructionDescriptor =
        let w = uint32 hw
        let make mnemonic rawMnemonic ops flow targets =
            { Offset = offset
              Length = 2
              Bytes = bytes
              Mnemonic = mnemonic
              RawMnemonic = rawMnemonic
              Operands = ops
              Flow = flow
              Targets = targets
              Arch = NotPresent // <-- Arm32Meta
              Comment = None }

        match w with
        // MOVS Rd, #imm8 : 0010 0 Rd[10:8] imm8[7:0]
        | Mask 0xF800u 0x2000u ->
            let rd = bits 10 8 w
            let imm = int64 (bits 7 0 w)
            make "MOVS" "MOV" [| regOp rd; immOp imm |] Normal [||]

        // ADDS Rd, Rn, #imm3 : 0001 110 imm3[8:6] Rn[5:3] Rd[2:0]
        | Mask 0xFE00u 0x1C00u ->
            let rd = bits 2 0 w
            let rn = bits 5 3 w
            let imm = int64 (bits 8 6 w)
            make "ADDS" "ADD" [| regOp rd; regOp rn; immOp imm |] Normal [||]

        // BX Rm : 0100 0111 0 Rm[6:3] 000
        | Mask 0xFF87u 0x4700u ->
            let rm = bits 6 3 w
            // BX LR (rm = 14) — это классический выход из функции!
            let flow = if rm = 14u then Return else Branch
            let targets = if rm = 14u then [||] else [| RegisterValue regNames[int rm] |]
            make "BX" "BX" [| regOp rm |] flow targets

        // BLX Rm : 0100 0111 1 Rm[6:3] 000
        | Mask 0xFF87u 0x4780u ->
            let rm = bits 6 3 w
            make "BLX" "BLX" [| regOp rm |] Call [| RegisterValue regNames[int rm] |]

        // PUSH {reg_list, LR} : 1011 010 M[8] reg_list[7:0]
        | Mask 0xFE00u 0xB400u ->
            let m = bits 8 8 w
            let mask = bits 7 0 w
            let regs =
                [ for i in 0 .. 7 do
                    if (mask &&& (1u <<< i)) <> 0u then yield regNames[i]
                  if m = 1u then yield "LR" ]
            let rawText = sprintf "{%s}" (String.concat ", " regs)
            make "PUSH" "PUSH" [| { Operand = Raw rawText; BytesOffset = 0; BytesLength = 2 } |] Normal [||]

        // POP {reg_list, PC} : 1011 110 P[8] reg_list[7:0]
        | Mask 0xFE00u 0xBC00u ->
            let p = bits 8 8 w
            let mask = bits 7 0 w
            let regs =
                [ for i in 0 .. 7 do
                    if (mask &&& (1u <<< i)) <> 0u then yield regNames[i]
                  if p = 1u then yield "PC" ]
            let rawText = sprintf "{%s}" (String.concat ", " regs)
            // Если в POP есть PC — это возврат из функции!
            let flow = if p = 1u then Return else Normal
            make "POP" "POP" [| { Operand = Raw rawText; BytesOffset = 0; BytesLength = 2 } |] flow [||]

        // B.cond label : 1101 cond[11:8] imm8[7:0] (кроме 1110=UDF и 1111=SVC)
        | Mask 0xF000u 0xD000u when (bits 11 8 w) < 14u ->
            let cond = condNames[int (bits 11 8 w)]
            let rel = (signExtend 8 (bits 7 0 w)) <<< 1
            // В ARM PC всегда на 4 байта впереди текущей Thumb-инструкции!
            let targetAddr = uint64 (int64 offset + 4L + rel)
            make $"B{cond}" "B"
                 [| { Operand = Relative(rel, 16); BytesOffset = 0; BytesLength = 1 } |]
                 Conditional
                 [| DirectAddress targetAddr |]

        // SVC #imm8 : 1101 1111 imm8[7:0]
        | Mask 0xFF00u 0xDF00u ->
            let imm = int64 (bits 7 0 w)
            make "SVC" "SVC" [| immOp imm |] Syscall [||]

        // B label (безусловный) : 1110 0 imm11[10:0]
        | Mask 0xF800u 0xE000u ->
            let rel = (signExtend 11 (bits 10 0 w)) <<< 1
            let targetAddr = uint64 (int64 offset + 4L + rel)
            make "B" "B"
                 [| { Operand = Relative(rel, 16); BytesOffset = 0; BytesLength = 2 } |]
                 Branch
                 [| DirectAddress targetAddr |]

        | _ ->
            make $"DCW 0x{hw:X4}" "DCW" [||] Trap [||]

    /// Точка входа для декодирования одной инструкции в режиме T32 (Thumb / Thumb-2)
    let decodeT32 (bytes: byte[]) (offset: int) : InstructionDescriptor option =
        if offset + 2 > bytes.Length then None
        else
            let hw1 = BitConverter.ToUInt16(bytes, offset)
            let top5 = hw1 >>> 11
            // Проверка: это 32-битная Thumb-2 инструкция (префиксы 0b11101, 0b11110, 0b11111)?
            if top5 = 0b11101us || top5 = 0b11110us || top5 = 0b11111us then
                if offset + 4 > bytes.Length then None
                else
                    let hw2 = BitConverter.ToUInt16(bytes, offset + 2)
                    let instrBytes = bytes[offset .. offset + 3]
                    // Здесь разбираются 32-битные Thumb-2 инструкции (например, BL, MOVW, MOVT, LDR.W)
                    // Пример для BL label (32-bit Thumb-2):
                    if (hw1 &&& 0xF800us) = 0xF000us && (hw2 &&& 0xD000us) = 0xD000us then
                        let s = uint32 ((hw1 >>> 10) &&& 1us)
                        let j1 = uint32 ((hw2 >>> 13) &&& 1us)
                        let j2 = uint32 ((hw2 >>> 11) &&& 1us)
                        let i1 = ~~~(j1 ^^^ s) &&& 1u
                        let i2 = ~~~(j2 ^^^ s) &&& 1u
                        let imm10 = uint32 (hw1 &&& 0x3FFus)
                        let imm11 = uint32 (hw2 &&& 0x7FFus)
                        let raw25 = (s <<< 24) ||| (i1 <<< 23) ||| (i2 <<< 22) ||| (imm10 <<< 12) ||| (imm11 <<< 1)
                        let rel = signExtend 25 raw25
                        let targetAddr = uint64 (int64 offset + 4L + rel)
                        Some {
                            Offset = offset
                            Length = 4
                            Bytes = instrBytes
                            Mnemonic = "BL"
                            RawMnemonic = "BL"
                            Operands = [| { Operand = Relative(rel, 32); BytesOffset = 0; BytesLength = 4 } |]
                            Flow = Call
                            Targets = [| DirectAddress targetAddr |]
                            Arch = NotPresent
                            Comment = None
                        }
                    else
                        Some {
                            Offset = offset
                            Length = 4
                            Bytes = instrBytes
                            Mnemonic = $"DCD 0x{hw1:X4}{hw2:X4}"
                            RawMnemonic = "DCD"
                            Operands = [||]
                            Flow = Trap
                            Targets = [||]
                            Arch = NotPresent
                            Comment = None
                        }
            else
                Some (decodeThumb16 offset hw1 bytes[offset .. offset + 1])
