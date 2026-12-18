# Upload a team file

This example uploads one file to the account associated with the credential. Pass the local file path explicitly and, optionally, the tags text as one argument. It reads the file into memory and sends its name and contents. The method returns the response text as received. A metadata object remains JSON text, and a JSON string keeps its surrounding quotes and escapes.

```csharp
using System;
using System.IO;
using Route4MeSDKLibrary.Managers;

if (args.Length < 1 || args.Length > 2)
    throw new ArgumentException("Supply a file path and optional tags.");
var credential = Environment.GetEnvironmentVariable("ROUTE4ME_API_KEY");
if (string.IsNullOrWhiteSpace(credential))
    throw new InvalidOperationException("Set ROUTE4ME_API_KEY.");
var contents = await File.ReadAllBytesAsync(args[0]);
var manager = new TeamManagementManagerV5(credential);
var upload = await manager.UploadTeamFileAsync(Path.GetFileName(args[0]), contents, args.Length == 2 ? args[1] : null);
if (upload.Item2 != null || upload.Item1 == null)
    throw new InvalidOperationException("The team file upload failed.");
Console.WriteLine("Team file uploaded.");
```

For a synchronous call, use `UploadTeamFile(fileName, contents, out var error, tags)`. A null tags argument omits the multipart field. An empty string sends an empty field.
