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
public class LE : IFlower {
    [Seed("Offset to the First data page", "some text about it.")]
    public uint DataPage { get; set; }

    [Seed(
        "Segment Table", 
        "This table located relative to NE header and describes every segment in the file"
    )]
    public Segment[] Segments { get; private set; }

    [FlowerConverter(
        "FAR -> File Offset",
        "Convert module far pointers into raw file offsets"
    )]
    public Task<long> GetFileOffset(uint objectNumber, long offset) => 
        Task.FromResult(objectNumber > 0 ? (Segments[objectNumber - 1].PageIndex << DataPage) + offset : 0); // Example of math

    // CreateAsync(...) is following

    public string Name => "LE Generate MDBook"
}

```

One warning what the listing is trying to focus on: 
"If segment table isn't filled the `GetFileOffset` converter call returns 0". 
In other words, this plugin must be initialized correct.

After calling "LE Generate MDBook" plugin the table will be initialized
and next requests to the Converter callback will be handled right.

To use converter dialog click menu `Element` then `Convert Pointer`
or call command palette and print "Convert Pointer". 

![converter call](/assets/flower_convert-call.png)

