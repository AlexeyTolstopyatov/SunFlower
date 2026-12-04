namespace Sunflower.Dasm.Managed

[<Sealed>]
type ManagedMemoryReference() =
    member val RawText: string = "" with get, set
    member val Base: string = null with get, set
    member val Index: string = null with get, set
    member val Scale: int = 0 with get, set
    member val Displacement: int64 = 0L with get, set
    member val Segment: string = null with get, set
    member val Width: int = 0 with get, set

    override a.ToString() = a.RawText
