# GammaDeck

A modern dark-studio Windows tool for screen **gamma, tone, color, curves, and monitor sharpness**, with profiles, global hotkeys, and a tray quick panel.
The main use case: switching to a brighter "night" profile with one key so dark games (e.g. Escape from Tarkov) become visible, and back again.

UI in **English and Turkish** (switchable, defaults to the system language).

## Features

- **3-panel Studio UI** with visual profile cards, live before/after split preview, and card-based adjustment inspector
- **Light & Tone:** Gamma, Exposure, Brightness, Contrast, Black Point, Black Level, White Level, Shadows, and Highlights (with inline numeric entry and double-click / right-click reset)
- **Color & Filters:** Color Temperature (Kelvin), Green–Magenta tint, Hue/Strength tint, Saturation, Black & White, and Colorblind correction (Protanopia, Deuteranopia, Tritanopia)
- **Tone Curves & Per-Channel Tuning:** Interactive RGB / R / G / B monotone cubic curve editor + per-channel Gamma / Brightness / Contrast
- **Monitor Sharpness (DDC/CI):** Reads and adjusts hardware monitor sharpness over `dxva2.dll` (VCP `0x87`) on supported displays
- **Before / After Preview:** Built-in test pattern, custom image loading, or one-click screen capture with a draggable split slider and quick presets (*Default, Night, Vivid, Warm, Cinema, Daylight*)
- **Tray Quick Panel:** Left-click the tray icon for instant profile switching, **Screen Dim** (0–80%), and **Eye Care** (4200 K) overlay
- **Profiles, Hotkeys & Auto-Switch:** Per-monitor or all-monitor profiles with global hotkeys (defaults: `Ctrl+Alt+1`, `Ctrl+Alt+2`; reset: `Ctrl+Alt+0`) and automatic foreground app/game switching (`EscapeFromTarkov.exe`, restores previous colors on Alt-Tab)
- **Safe Lifecycle:** Original gamma ramps, color matrix, and DDC/CI sharpness are restored on exit and on crashes; optional 2.5 s re-apply and `GdiIcmGammaRange` / HDR detection

Profiles and settings are stored in `%AppData%\GammaDeck\config.json`.

## How it works / anti-cheat

GammaDeck uses standard Windows APIs only:
- `GetDeviceGammaRamp` / `SetDeviceGammaRamp` (GDI) for tone and white-balance LUTs
- `MagSetFullscreenColorEffect` (Windows Magnification API, same mechanism as built-in Windows color filters) for Saturation, Black & White, and Colorblind matrices
- `GetVCPFeatureAndVCPFeatureReply` / `SetVCPFeature` (`dxva2.dll` DDC/CI) for hardware sharpness
- `GetForegroundWindow` + `CreateToolhelp32Snapshot` when auto-profile switching is enabled (never opens a handle to game processes)

It does **not** inject into, hook, overlay, or read memory of game processes. (No warranty: every game's rules are its own.)

## Windows gamma range limit

By default Windows rejects ramps that deviate too far from linear, so strong settings may fail ("Windows rejected this ramp").
Setting this registry value removes the limit:

```
HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ICM
GdiIcmGammaRange (DWORD) = 256
```

GammaDeck shows a notice when the value is missing and offers a button that sets it through a UAC prompt. It never changes it silently. Sign out or restart Windows afterwards.

## Limitations

- **HDR:** gamma ramps have no effect while Windows HDR is on. GammaDeck shows a notice; turn HDR off for that display.
- **Saturation / B&W / Colorblind:** use the Windows desktop compositor color filter (`Magnification.dll`), which applies across all monitors and requires windowed / borderless mode in games (exclusive fullscreen bypasses it).
- **DDC/CI Sharpness:** laptop internal panels and monitors with DDC/CI disabled in their OSD do not respond.
- Some exclusive-fullscreen games reset the gamma ramp; keep "Re-apply every 2.5 s" enabled or use borderless windowed mode.

## Download / SmartScreen

Get `GammaDeck.exe` from [Releases](../../releases). It is a single self-contained file (no .NET install needed).
The exe is not code-signed, so Windows SmartScreen may say *"Windows protected your PC / unknown publisher"*. Click **More info → Run anyway**, or build it yourself.

## Build

Requires the .NET 10 SDK.

```
dotnet build src/GammaDeck/GammaDeck.csproj
dotnet test tests/GammaDeck.Tests/GammaDeck.Tests.csproj
dotnet publish src/GammaDeck/GammaDeck.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true
```

Pushing a tag like `v1.3.0` runs the GitHub Actions workflow, which builds the exe and attaches it to a release.

---

## Türkçe

**GammaDeck**, ekranın **gama, ton, renk, eğri ve monitör keskinliği** ayarlarını yöneten; profiller, genel kısayollar ve tepsi hızlı paneli sunan modern koyu temalı bir Windows aracıdır. Asıl amaç: Escape from Tarkov gibi karanlık oyunlarda tek tuşla daha aydınlık bir "gece" profiline geçmek.

- **3 Bölmeli Stüdyo Arayüzü:** Sol panelde görsel profil kartları, ortada sürgülü Öncesi/Sonrası önizleme ve hazır ayarlar, sağda Işık/Renk/Keskinlik/Siyah-Beyaz/Renk Körlüğü, Etkileşimli Eğriler, Kanal bazlı ayar ve Seçenekler.
- **Tepsi Hızlı Paneli:** Tepsi simgesine sol tıklayarak profiller arası hızlı geçiş yapabilir, **Ekran Karartma (%0–80)** ve **Göz Koruma (4200 K)** açabilirsiniz.
- **Nasıl çalışır / anti-cheat:** Ton/gama için Windows GDI `SetDeviceGammaRamp`, doygunluk/renk körlüğü için Windows Büyütme API'si (`Magnification.dll`), keskinlik için DDC/CI (`dxva2.dll`) kullanır. Uygulama/oyun algılama aktifken yalnızca ön plandaki pencerenin `.exe` adını (`GetForegroundWindow` + `CreateToolhelp32Snapshot`) okur; oyun process'ine handle açmaz, enjeksiyon veya bellek okuma yapmaz.
- **Profiller, kısayollar ve otomatik geçiş:** Varsayılan `Ctrl+Alt+1` (Masaüstü), `Ctrl+Alt+2` (Tarkov Gece), `Ctrl+Alt+0` (sıfırla). Her profile uygulama/oyun adı (örn. `EscapeFromTarkov.exe`) bağlanabilir; Alt-Tab ile çıkıldığında önceki renkler otomatik geri yüklenir. Ayarlar `%AppData%\GammaDeck\config.json` içindedir.
- **GdiIcmGammaRange:** Windows güçlü eğrileri varsayılan olarak reddeder. `HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ICM` altında `GdiIcmGammaRange` = 256 (DWORD) bu sınırı kaldırır. Uygulama bunu sessizce yapmaz; yönetici onayı (UAC) isteyen bir buton sunar.
- **HDR:** HDR açıkken gama eğrisi etkisizdir; uygulama uyarı gösterir.
- **SmartScreen:** Exe imzalı olmadığı için "Windows bilgisayarınızı korudu / bilinmeyen yayımcı" uyarısı çıkabilir: **Ek bilgi → Yine de çalıştır**.
- Uygulama kapanırken veya çökerken orijinal ekran renklerini, renk matrisini ve monitör keskinliğini geri yükler.

## License

[MIT](LICENSE)
