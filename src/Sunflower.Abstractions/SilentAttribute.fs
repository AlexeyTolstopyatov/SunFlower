namespace Sunflower.Abstraction

open System

/// <summary>
/// Silent objects are will be ignored by reflection submodule 
/// </summary>
[<Class>]
type SilentAttribute() = inherit Attribute()

