namespace Sunflower.Abstraction

open System
open System.ComponentModel

/// <summary>
/// Silent objects are will be ignored by reflection submodule 
/// </summary>
[<Class>]
type SilentAttribute() = inherit Attribute()

