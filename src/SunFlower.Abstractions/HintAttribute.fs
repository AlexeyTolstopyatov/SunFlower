namespace Sunflower.Abstractions

open System

/// <summary>
/// Little description hint for entry point parameters 
/// </summary>
[<Class>]
[<AllowNullLiteral>]
[<AttributeUsage(AttributeTargets.Parameter)>]
type HintAttribute(desc: string) =
    inherit Attribute()
    member _.Description = desc