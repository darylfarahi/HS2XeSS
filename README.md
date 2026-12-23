# HS2 XeSS

Plugin BepInEx 5 (Mono) untuk Honey Select 2 Libido DX: render 3D di resolusi lebih rendah, lalu di-upscale dengan Intel XeSS (DirectX 11).

> **Status: alpha, belum dites di game.**

## Kebutuhan
- GPU Intel Arc dengan driver terbaru (XeSS DX11 tidak jalan di GPU lain)
- Honey Select 2 Libido DX, BepInEx 5.4.x, ConfigurationManager

## Fitur
- Mode: Off, UltraQuality (1.3x), Quality (1.5x), Balanced (1.7x), Performance (2.0x)
- Opsi debug: FlipJitter, FlipMotion

## Pasang
Salin ke `BepInEx/plugins/HS2XeSS/`: `HS2XeSS.dll`, `AiShoujoXeSSBridge.dll`, `libxess_dx11.dll`.
Jangan pasang bersamaan dengan plugin FSR. Matikan anti-aliasing (Better AA / TAA), lalu atur lewat F1.

## Build
- `src/bridge.cpp`: MinGW-w64, dengan `xess.h` dan `xess_d3d11.h` dari https://github.com/intel/xess (folder `inc/xess`) di folder kerja:
  `x86_64-w64-mingw32-g++ -shared -O2 -static -I. -o AiShoujoXeSSBridge.dll src/bridge.cpp`
- `src/Plugin.cs`: class library .NET Framework 4.6 dengan referensi `BepInEx.dll` dan `UnityEngine*.dll` dari folder game.

## Masalah umum
| Gejala | Coba |
|---|---|
| Gambar diam bergetar/buram | FlipJitter |
| Bayangan pada objek bergerak | FlipMotion |
| `Status XeSS:` negatif di LogOutput.log | XeSS gagal: cek GPU dan driver |

## Lisensi
`libxess_dx11.dll` milik Intel, tunduk pada lisensi XeSS SDK (`XeSS-LICENSE.txt`).
