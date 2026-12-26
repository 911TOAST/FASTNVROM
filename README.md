# FASTNVROM

**FASTNVROM** is a Windows x64 WinUI 3 utility for auditing NVIDIA GPU VBIOS configuration and building `romOverride` registry patches from stock and modded VBIOS images.

The app generates apply/remove `.reg` files and can import the apply file through Windows elevation. It does not write to the GPU flash chip.

> [!WARNING]
> `romOverride` changes how the NVIDIA driver loads VBIOS data. Use only ROM images you trust and for hardware you own. Back up your system, use a known-good stock ROM, and expect that a reboot or full Windows restart may be required. Compatibility varies by GPU and driver; this is not a physical flash utility and does not guarantee that every ROM or GPU combination will work.

## Features

- **GPU audit** — reads WMI, `nvidia-smi`, the Windows display-adapter registry, Fast Startup state, and active `romOverride*` values.
- **Stock VBIOS dump** — optionally invokes bundled `nvflash64.exe` to save the installed VBIOS.
- **ROM validation** — checks file size, `55 AA` ROM signature, 512-byte alignment, PCI vendor/device data, and SHA-256.
- **Byte-level diff** — compares stock and modded images of equal size and previews changed ranges.
- **Chunk generation** — combines nearby differences into `romOverride00`, `romOverride01`, and subsequent values using the same limits used by the patch format.
- **Registry controls** — saves UTF-16 `.reg` files, applies a patch through UAC elevation, and removes active overrides.
- **WinUI 3 interface** — includes separate GPU audit and Patcher views.

## Requirements

- Windows 10 1809 or newer, on x64
- An NVIDIA GPU for GPU and registry auditing
- Administrator access for applying or removing registry overrides
- `nvidia-smi` for optional live VBIOS, driver, and clock details
- `nvflash64.exe` only for the optional stock-ROM dump feature

The project targets `.NET 8` (`net8.0-windows10.0.19041.0`) and is built for `win-x64`.

## How to use

### 1. Audit the GPU

Open **Overview** and select **Refresh**. The audit shows:

- GPU name and PNP device ID
- VBIOS and NVIDIA driver versions
- Maximum core and memory clock values reported by `nvidia-smi`
- The detected display-adapter registry key
- Whether Fast Startup is enabled
- Existing `romOverride*` values

Disable Fast Startup if Windows does not reload the override reliably after a reboot.

### 2. Load a stock ROM

On **romOverride Patcher**, choose the stock ROM with **Browse** or, when available, **Dump (nvflash)**.

For the dump feature, place `nvflash64.exe` or `nvflash.exe` in:

```text
<application directory>\Assets\Tools\
```

Dumped stock files are created under the app's local application-data directory:

```text
%LOCALAPPDATA%\FASTNVROM\dumps\
```

### 3. Load the modded ROM

Choose the modded `.rom` or `.bin` file with **Browse**.

Both files must:

- Be between 16 KB and 8 MB
- Contain the `55 AA` ROM signature
- Have the exact same file size
- Have at least one byte difference

The app reports size, alignment, checksum, vendor/device ID, and SHA-256 diagnostics while loading each file.

### 4. Build and review the patch

The Patcher automatically generates a preview once both ROMs are valid.

The VBIOS version field accepts five hexadecimal components, for example:

```text
82.07.a9.00.01
```

If a valid NVIDIA VBIOS version is detected during the audit, the field is populated automatically. Invalid or empty versions fall back to the default `82.07.a9.00.01` value used by the patch builder.

Review the value name, ROM offset, payload length, and modded-byte preview for each chunk.

### 5. Save or apply

Choose **Save .reg Files** to export:

- `apply_romOverride.reg`
- `remove_romOverride.reg`

Choose **Apply to Registry** to:

1. Remove existing `romOverride*` values detected in the adapter key.
2. Import the generated apply file with UAC elevation.
3. Refresh the GPU audit.

Restart Windows for the NVIDIA driver to reload the override.

Use **Remove Overrides** or import `remove_romOverride.reg` to remove active entries. Restart Windows again afterward.

## Patch format

For each changed range, FASTNVROM creates a binary payload containing:

```text
[5-byte VBIOS version]
[3-byte little-endian ROM offset]
[2-byte big-endian chunk length]
[modded ROM bytes]
```

The ranges follow the byte-diff chunking algorithm used by the app:

- Adjacent differences are grouped when the gap is 6 bytes or less.
- A chunk is split if it would exceed 75 bytes.

The generated values are written beneath the detected NVIDIA display-adapter key:

```text
HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Class\
{4d36e968-e325-11ce-bfc1-08002be10318}\<adapter instance>
```

## Build from source

### Prerequisites

- Visual Studio 2022 with the **.NET desktop development** workload
- **Windows 10 SDK** 10.0.19041 or newer
- .NET 8 SDK
- WinUI 3 / Windows App SDK build support

### Build

From the repository directory:

```powershell
dotnet restore FASTNVROM.csproj
dotnet build FASTNVROM.csproj --configuration Release --runtime win-x64
```

Open `FASTNVROM.csproj` in Visual Studio for the most direct run/debug experience.

The project is configured with `WindowsPackageType=None`, `WindowsAppSDKSelfContained=true`, and `RuntimeIdentifier=win-x64`.

## Project layout

```text
FASTNVROM/
├── Models/          ROM, GPU, and patch data structures
├── Pages/           Overview and Patcher WinUI 3 views
├── Services/        GPU audit, ROM validation/dump, and .reg generation
├── ViewModels/      Shared application state
├── Controls/        Liquid Glass panel UI
├── MainWindow.xaml  Main navigation shell
└── FASTNVROM.csproj .NET / WinUI 3 project configuration
```

## License

FASTNVROM is released under the [GNU General Public License v3.0](LICENSE).
