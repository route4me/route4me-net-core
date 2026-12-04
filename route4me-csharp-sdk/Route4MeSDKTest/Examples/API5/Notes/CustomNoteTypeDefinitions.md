# List and create custom note type definitions

These methods use the V5 `/custom-note-type` resource. Listing returns an array. The SDK sends the service credential in its bearer header.

```csharp
using System;
using Route4MeSDKLibrary.Managers;

var key = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
if (string.IsNullOrWhiteSpace(key)) throw new InvalidOperationException("Set ROUTE4ME_API_KEY.");

var notes = new NotesManagerV5(key);
var listed = await notes.GetCustomNoteTypeDefinitionsAsync();
if (listed.Item2 != null || listed.Item1 == null)
    throw new InvalidOperationException("Could not list custom note types.");
Console.WriteLine($"Definitions: {listed.Item1.Length}");

// Pass both a name and at least one value to deliberately create an account definition.
if (args.Length >= 2)
{
    var created = await notes.CreateCustomNoteTypeDefinitionAsync(args[0], args[1..]);
    if (created.Item2 != null || created.Item1 == null)
        throw new InvalidOperationException("Could not create the custom note type.");
    if (created.Item1.Affected.HasValue)
        Console.WriteLine($"Affected records: {created.Item1.Affected.Value}");
    else if (created.Item1.Type != null)
        Console.WriteLine("The service echoed the definition.");
    else
        Console.WriteLine("The service supplied no affected count or echoed definition.");
}
```

Synchronous callers can use `GetCustomNoteTypeDefinitions(out var error)` and `CreateCustomNoteTypeDefinition(name, values, out var error)`. The existing `GetNoteCustomTypes` and `CreateNoteCustomType` methods use the separate `/notes/custom-types` resource and its collection response.
