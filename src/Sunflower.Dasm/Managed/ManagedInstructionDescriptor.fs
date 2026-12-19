namespace Sunflower.Dasm.Managed

open System

[<AllowNullLiteral>]
[<Sealed>]
type ManagedInstructionDescriptor() =
    member val Offset: int = 0
        with get, set

    member val Length: int = 0
        with get, set

    member val Bytes: byte[] =
        [||] with get, set

    member val Mnemonic: string = String.Empty
        with get, set

    member val RawMnemonic: string = String.Empty
        with get, set
    
    member val Operands: ManagedOperand[] =
        [||] with get, set
    
    member val Flow: ManagedFlowControl =
        ManagedFlowControl.Normal with get, set
    
    member val Targets: ManagedTargetReference[] =
        [||] with get, set
    
    member val Arch: ManagedArchMetadata =
        { new ManagedArchMetadata() with
          override this.Equals(obj) = base.Equals(obj) } with get, set
    
    member val Comment: string = null
        with get, set

    override this.ToString() =
        $"0x%X{this.Offset}: %s{this.Mnemonic}"
