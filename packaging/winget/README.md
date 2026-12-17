# winget manifest template

A portable package: the release's single exe is the installer itself (`InstallerType: portable`, one installer per
architecture), winget puts it on the PATH and adds the command alias `winuiamcp`. Users install it with `winget install DVSProductions.WinUiaMcp`
and then run `winuiamcp setup` to register it with their MCP clients.

The three files in `template/` are a template in the multi-file manifest format (schema 1.28.0, what
winget-pkgs asks for in 2026-12). The placeholders are valid values on purpose, so the template itself
passes `winget validate template`, with one warning: the two placeholder hashes are the same.

| Placeholder | Meaning |
|---|---|
| `DVSProductions` | The GitHub account that owns the repository (also the winget publisher part of `PackageIdentifier`). `-Owner` replaces it, for a fork. |
| `0.0.0` / `v0.0.0` | The release version and its tag. |
| `0000...` (64 zeros) | The SHA-256 of each exe. |
| `DVSProductions` in `LicenseUrl` | Also replaced; the license is MIT (`License: MIT`, the repository's `LICENSE`). |

## Fill in a release

After the release workflow has produced the exes (`WinUiaMcp-win-x64.exe` and
`WinUiaMcp-win-arm64.exe`), download them to a folder and run:

```powershell
pwsh packaging/winget/New-WingetManifest.ps1 -Version 0.1.0 -ExeFolder .\dist -Output .\manifests\0.1.0
winget validate .\manifests\0.1.0
```

The script computes the hashes from the exes; the URLs are the release's asset URLs. Because the exe
is not signed, winget (and SmartScreen) may warn on first run. The `InstallerUrl` must be the final,
permanent asset URL.

## Submit to winget-pkgs

winget packages live in the [microsoft/winget-pkgs](https://github.com/microsoft/winget-pkgs) repository.

1. Fork it and put the three filled files in
   `manifests/<first letter of the owner, lowercase>/<Owner>/WinUiaMcp/<Version>/`.
2. Test it locally (needs `winget settings --enable LocalManifestFiles` once):
   `winget install --manifest .\manifests\0.1.0`, then `winuiamcp --version`.
3. Open a pull request. Its automated checks validate the manifest, download and run the installer,
   and scan it. A moderator merges it.

For later versions, `wingetcreate update DVSProductions.WinUiaMcp --version <v> --urls <x64 exe url> <arm64 exe url> --submit`
(Microsoft's `wingetcreate` tool) does the same in one step.
