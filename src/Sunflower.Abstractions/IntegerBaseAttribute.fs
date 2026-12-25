namespace Sunflower.Abstractions

open System

[<Class>]
[<AllowNullLiteral>]
[<AttributeUsage (AttributeTargets.Property ||| AttributeTargets.Field)>]
type IntegerBaseAttribute(ibase: uint) =
    inherit Attribute()
    member public _.Base = ibase
