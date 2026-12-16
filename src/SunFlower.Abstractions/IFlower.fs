namespace SunFlower.Abstractions

/// <summary>
/// Marker interface for a Sunflower plugin ("flower").
///
/// A flower must expose a <c>Name</c> and a public instance method named
/// <c>CreateAsync</c> returning a <c>Task</c>. The <c>CreateAsync</c> parameters
/// are the flower's declared inputs (annotated with [FlowerInput]); the kernel
/// discovers the entry point by reflection, so the signature is free-form.
/// </summary>
type IFlower =
    abstract member Name : string