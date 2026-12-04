namespace Sunflower.Dasm.Managed

open System

[<AbstractClass>]
type ManagedArchMetadata() =
    override _.ToString() = String.Empty

[<Sealed>]
type ManagedIntelMeta(isFar: bool, opcodeBytes: byte[], modRm: Nullable<byte>) =
    inherit ManagedArchMetadata()
    member _.IsFar = isFar
    member _.OpcodeBytes = opcodeBytes
    member _.ModRm = modRm
    override _.ToString() = "Intel"

[<Sealed>]
type ManagedArm64Meta(condition: string) =
    inherit ManagedArchMetadata()
    member _.Condition = condition
    override _.ToString() = "Arm64"

[<Sealed>]
type ManagedNoArchMeta() =
    inherit ManagedArchMetadata()
    override _.ToString() = "N/A"

