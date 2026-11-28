# WitchyBND for Bloodborne

This Windows x64 build of WitchyBND is for the BB Reborne DIY Tool. It uses the bundled Bloodborne Paramdex and TAE template. Commands run without prompts, automatic updates, a console window, or roaming user settings.

## Use

```powershell
WitchyBND.exe --passive --unpack --bnd --recursive `
  --param-cell-style Attribute --param-default-value-threshold 1 `
  gameparam.parambnd.dcx

WitchyBND.exe --passive --repack --bnd --recursive gameparam-parambnd-dcx
```

Use `--bnd` for generic binders and `--special` for specialized handling. Use `--recursive` when nested members should be processed automatically. The bundled defaults select specialized binder handling, strict parsing, parallel processing and the Attribute PARAM export style. Use `--singlethread` or `--flexible` when a specific call requires it. When repacking over an existing output outside a Git working tree, WitchyBND keeps a sibling `.bak` file.

`--param-cell-style` accepts `Attribute`, `Element`, and `CSV`. `--param-default-value-threshold` accepts values from 0 to 1. Use 0 to disable XML default-value storage. The default is 1. Repack reads the style and default values stored in the edited XML. New PARAM exports use the latest available Bloodborne definitions when there is no explicit regulation version.

A successful command exits with code 0. Processing failures exit with code 1, and invalid command-line arguments exit with code 2. `--silent` suppresses normal processing output. `--help` shows the command-line options.

## Rebuild

Build from the `codex/bloodborne-diy` source branch with the .NET 10 SDK and the pinned submodules. Use a new publish directory.

```powershell
git submodule update --init --recursive
dotnet publish WitchyBND/WitchyBND.csproj -c Release -r win-x64 --self-contained true `
  -o ./bin/bloodborne-win-x64 -p:PublishSingleFile=true -p:PublishTrimmed=false `
  -p:PublishReadyToRun=false
```

Keep `Assets` and `libzstd.dll` beside the executable. If you use a format requiring Oodle, supply a compatible library beside the executable. The audited Bloodborne archives use their original compression without an Oodle installation.

WitchyBND by ividyon. See the bundled license and third-party notices.
