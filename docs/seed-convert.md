# Plugin Converter API

<img src="../assets/sunflower.svg" height="128" width="128" align="right">

Since the Sunflower 5.0 the extern flower plugins can represent 
a Flower Converter function pointers to kernel and client area.
This feature application was found in cases when value computation requires
a specific context and can't be computed by pure math.

For example old segment adressing space requires a file segment locations
to compute file offsets or recompute far pointers back. All what we have in
this case are segment number and offset in the segment. 
Pure mathematic function can't find a solution because of segment location and
alignment are varries by file to file.  

Abstractions are present the `[FlowerConvert]` attribute which applies to
functions or methods at the flower plugin side. Using this attribute the kernel
caches all possible converter pointers to provide it next in the client.

Application of it presented next on the listing

```csharp
[Flower(FlowerTarget.Data)]
[FlowerVersionContract(5, 0, 0)]
public class NE : IFlower {
    [Seed("Alignment Shift", "some text about it.")]
    public ushort Shift { get; set; }

    [Seed(
        "Segment Table", 
        "This table located relative to NE header and describes every segment in the file"
    )]
    public Segment[] Segments { get; private set; }

    [FlowerConverter(
        "Module FAR -> File Offset",
        "Compute file offset using loaded segment table dump"
    )]
    public Task<long> GetFileOffset(ushort segmentNumber, long offset) => 
        Task.FromResult(segmentOffset > 0 ? (Segments[segmentNumber - 1].FileOffset << Shift) + offset : 0);

    // CreateAsync(...) is following

    public string Name => "Win16 Executable Dump"
}

```

One warning what the listing is trying to focus on: 
"If segment table isn't filled the `GetFileOffset` converter call returns 0". 
In other words, this plugin must be initialized correct.
