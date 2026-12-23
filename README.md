# HS2 XeSS

A BepInEx 5 (Mono) plugin for Honey Select 2 Libido DX that renders 3D graphics at a lower resolution and then upscales them using Intel XeSS (DirectX 11).

> **Status: Alpha, not yet tested in-game.**

## Requirements
- Intel Arc GPU with the latest drivers (XeSS DX11 does not work on other GPUs).
- Honey Select 2 Libido DX, BepInEx 5.4.x, and ConfigurationManager.

## Features
- Modes: Off, UltraQuality (1.3x), Quality (1.5x), Balanced (1.7x), and Performance (2.0x).
- Debug options: FlipJitter and FlipMotion.

## Installation
Copy the following files into `BepInEx/plugins/HS2XeSS/`:
- `HS2XeSS.dll`
- `AiShoujoXeSSBridge.dll`
- `libxess_dx11.dll`

Do not install this alongside an FSR plugin. Disable anti-aliasing (Better AA / TAA), then configure the plugin through the F1 menu.

## Building

- `src/bridge.cpp`: Build using MinGW-w64, with `xess.h` and `xess_d3d11.h` from https://github.com/intel/xess (located in the `inc/xess` directory) placed in the working directory:

  `x86_64-w64-mingw32-g++ -shared -O2 -static -I. -o AiShoujoXeSSBridge.dll src/bridge.cpp`

- `src/Plugin.cs`: Build as a .NET Framework 4.6 class library, referencing `BepInEx.dll` and `UnityEngine*.dll` from the game directory.

## Common Issues

| Symptom | Solution |
|---|---|
| Static objects appear to flicker or look blurry | Try enabling FlipJitter |
| Ghosting or shadows around moving objects | Try enabling FlipMotion |
| Negative `Status XeSS:` value in LogOutput.log | XeSS initialization failed. Check your GPU and drivers. |

## License

`libxess_dx11.dll` is owned by Intel and is subject to the XeSS SDK license (`XeSS-LICENSE.txt`).
