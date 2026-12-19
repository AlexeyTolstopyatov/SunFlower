namespace Sunflower.Dasm.Managed

type ManagedFlowControl =
    /// Normal instruction (fall-through)
    | Normal = 0
    /// Conditional jump taken-target or fall-through
    | Conditional = 1
    /// Unconditional jump only taken-target
    | Branch = 2
    /// Call target with fall-through after return
    | Call = 3
    /// Return from subroutine, unpredictable target
    | Return = 4
    /// Interrupt or system call
    | Syscall = 5
    /// Stop / breakpoint / undefined
    | Trap = 6
