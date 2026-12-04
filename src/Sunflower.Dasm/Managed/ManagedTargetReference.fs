namespace Sunflower.Dasm.Managed

open System

[<AbstractClass>]
type ManagedTargetReference() =
    override _.ToString() = ""

[<Sealed>]
type ManagedDirectTarget(address: uint64) =
    inherit ManagedTargetReference()
    member _.Address = address
    override _.ToString() = $"0x%X{address}"

[<Sealed>]
type ManagedRegisterTarget(registerName: string) =
    inherit ManagedTargetReference()
    member _.RegisterName = registerName
    override _.ToString() = registerName

[<Sealed>]
type ManagedMemoryTarget(memory: ManagedMemoryReference) =
    inherit ManagedTargetReference()
    member _.Memory = memory
    override _.ToString() = memory.RawText

[<Sealed>]
type ManagedJumpTableTarget(tableAddress: Nullable<uint64>) =
    inherit ManagedTargetReference()
    member _.TableAddress = tableAddress

    override _.ToString() =
        if tableAddress.HasValue then
            $"jmp-table @ 0x%X{tableAddress.Value}".ToUpper()
        else
            "jmp-table".ToUpper()

[<Sealed>]
type ManagedFarTarget(segment: uint16, offset: uint64, width: int) =
    inherit ManagedTargetReference()
    member _.Segment = segment
    member _.Offset = offset
    
    override _.ToString() = "0x" + segment.ToString("X4") + offset.ToString($"X{width * 2}")
