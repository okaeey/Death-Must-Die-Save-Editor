# Build Death Workshop 1.0.0

## Requirements

- 64-bit Windows with .NET Framework 4.8.
- Windows PowerShell 5.1 or PowerShell 7.
- Microsoft .NET SDK 8.0.425. It provides the compiler and the .NET Framework build of Json.NET 13.0.3.

Run these commands from the extracted source directory.

~~~powershell
.\build.ps1
.\package.ps1
~~~

The default output directory is `out`. The build creates **DeathWorkshop.exe**, its configuration and the Json.NET DLL. Packaging creates **DeathWorkshop-1.0.0-Windows.zip** with those files, the player documentation and third-party notices. A companion file contains its SHA-256 checksum.

Both scripts accept `-Output` to choose an output directory. A different .NET 8 SDK can be used for compilation with the reviewed DLL supplied to `build.ps1` via `-JsonAssembly`. See [dependencies.json](dependencies.json) for the expected version and hash. Use the specified SDK when comparing builds byte for byte.

Application code and resources live in `src`. Compilation and packaging do not require the game installation. Running the editor against real saves requires the [supported game build](README.md#before-you-use-it).