# Build Death Workshop 1.0.2

## Requirements

- 64-bit Windows with .NET Framework 4.8.
- Windows PowerShell 5.1 or PowerShell 7.
- Microsoft .NET SDK 8.0.425. It provides the compiler and the .NET Framework build of Json.NET 13.0.3.

Run these commands from the repository root (or extracted source directory):

```powershell
.\scripts\build.ps1
.\scripts\package.ps1
```

The default output directory is `out`. The build creates **DeathWorkshop.exe**, its configuration file, and the Json.NET DLL. Packaging creates **DeathWorkshop-1.0.2-Windows.zip** with those 3 runtime files plus `README.md`, `LICENSE`, and `THIRD-PARTY-NOTICES.txt` (6 files total), along with a companion `.sha256` checksum file.

Both scripts accept `-Output` to choose an output directory. A different .NET 8 SDK can be used for compilation with the reviewed DLL supplied to `scripts\build.ps1` via `-JsonAssembly`. See [scripts/dependencies.json](../scripts/dependencies.json) for the expected version and hash. Use the specified SDK when comparing builds byte for byte.

Application code and resources live in `src`. Compilation and packaging do not require the game installation. Running the editor against real saves requires the [supported game build](../README.md#before-you-use-it).
