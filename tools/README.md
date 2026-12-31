# Random number comparison

Checks that a C++ and a C# implementation of the [random number rules](../sopwith3/docs/rng-rules.md) print identical output.

Both sides are standalone copies of the rules and do not run the game. To check the game itself, use `check.ps1` in the repository root.

```powershell
powershell -ExecutionPolicy Bypass -File tools/run-rng-parity.ps1
```

Options: `-Tokens full,computer`, `-Steps 16,128,1024`, `-SkipBuild`.

Needs `mingw32-make` on the PATH (`C:\msys64\mingw64\bin`) and the .NET 10 SDK.
