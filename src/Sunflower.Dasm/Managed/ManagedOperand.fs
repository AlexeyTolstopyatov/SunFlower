namespace Sunflower.Dasm.Managed

open System
open Sunflower.Dasm

[<AbstractClass>]
type ManagedOperand(bytesOffset: int, bytesLength: int) =
    member _.BytesOffset = bytesOffset
    member _.BytesLength = bytesLength
    override _.ToString() = ""

[<Sealed>]
type ManagedRegisterOperand(name: string, width: int, bytesOffset: int, bytesLength: int) =
    inherit ManagedOperand(bytesOffset, bytesLength)
    member _.Name = name
    member _.Width = width
    override _.ToString() = name

[<Sealed>]
type ManagedImmediateOperand(value: uint64, signed: bool, width: int, bytesOffset: int, bytesLength: int) =
    inherit ManagedOperand(bytesOffset, bytesLength)
    member _.Value = value
    member _.Signed = signed
    member _.Width = width
    override _.ToString() = $"0x%X{value}"

[<Sealed>]
type ManagedRelativeOperand(offset: int64, width: int, bytesOffset: int, bytesLength: int) =
    inherit ManagedOperand(bytesOffset, bytesLength)
    member _.Offset = offset
    member _.Width = width
    override _.ToString() = $"rel %d{offset}"

[<Sealed>]
type ManagedAbsoluteOperand(address: uint64, width: int, bytesOffset: int, bytesLength: int) =
    inherit ManagedOperand(bytesOffset, bytesLength)
    member _.Address = address
    member _.Width = width
    override _.ToString() = $"[0x%X{address}]"

[<Sealed>]
type ManagedMemoryOperand(memory: ManagedMemoryReference, bytesOffset: int, bytesLength: int) =
    inherit ManagedOperand(bytesOffset, bytesLength)
    member _.Memory = memory
    override _.ToString() = memory.RawText

[<Sealed>]
type ManagedFarPointerOperand(segment: uint16, offset: uint64, width: int, bytesOffset: int, bytesLength: int) =
    inherit ManagedOperand(bytesOffset, bytesLength)
    member _.Segment = segment
    member _.Offset = offset
    member _.Width = width
    override _.ToString() = "0x" + segment.ToString("X4") + offset.ToString($"X{width * 2}")

[<Sealed>]
type ManagedConditionOperand(code: string, bytesOffset: int, bytesLength: int) =
    inherit ManagedOperand(bytesOffset, bytesLength)
    member _.Code = code
    override _.ToString() = code

[<Sealed>]
type ManagedRawOperand(text: string, bytesOffset: int, bytesLength: int) =
    inherit ManagedOperand(bytesOffset, bytesLength)
    member _.Text = text
    override _.ToString() = text
