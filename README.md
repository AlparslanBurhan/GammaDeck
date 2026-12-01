# GammaDeck

A dark, game-oriented Windows tool for screen **gamma, tone, color and curves**, with profiles, global hotkeys and a tray quick panel.
The main use case: switching to a brighter "night" profile with one key so dark games (e.g. Escape from Tarkov) become visible, and back again.

UI in **English and Turkish** (switchable, defaults to the system language).

## Features

- **Adjust tab**
  - *Light:* gamma, exposure, brightness, contrast, black point, black level, white level, shadows, highlights
  - *Color:* saturation, temperature (K), green–magenta, tint color + strength
  - *Sharpen:* the monitor's own sharpness over DDC/CI (external monitors that support it)
  - *Black & White* and *Colorblind* correction (protanopia / deuteranopia / tritanopia)
- **Curves tab:** point-based RGB / R / G / B tone curves
- **Channels tab:** per-channel gamma / brightness / contrast
- **Before / after preview** with a draggable split, on a built-in test pattern (near-black steps show shadow detail), a loaded image or a screenshot. "Show on screen" off = edit against the preview without touching the screen
- Built-in presets: Default, Night, Vivid, Warm, Cinema, Daylight
- **Tray quick panel** (left-click the tray icon): on/off, profile tiles with previews, screen dim, eye care (warm tint), reset, quit
- Per-monitor or all monitors, including display hotplug support
- Profiles (e.g. *Desktop*, *Tarkov Night*) with global hotkeys (defaults: `Ctrl+Alt+1`, `Ctrl+Alt+2`; reset: `Ctrl+Alt+0`)
- Optional automatic profile switching by foreground app/game (e.g. `EscapeFromTarkov.exe`), restoring your previous colors when you Alt-Tab out
- Tray icon with quick profile switching (active checkmark); optional start with Windows and optional auto-apply of last active profile on startup
- The original ramp is saved at startup and restored on exit and on crashes
- Optional re-apply every 2.5 s, for games that reset the ramp in exclusive fullscreen
- Detects the `GdiIcmGammaRange` limit and HDR (see below)

Profiles and settings are stored in `%AppData%\GammaDeck\config.json`.

## How it works / anti-cheat

GammaDeck only calls the Windows GDI functions `GetDeviceGammaRamp` / `SetDeviceGammaRamp`, which set the GPU's output lookup table (the same mechanism as Windows calibration and old tools like Gamma Panel).
If auto-profile switching is enabled for an app, it only reads the foreground window's executable filename via `GetForegroundWindow` and a Toolhelp process snapshot (`CreateToolhelp32Snapshot`). It never opens a handle to the game process.
Saturation, black & white and colorblind correction need cross-channel mixing, which a gamma ramp cannot do; they use the Windows Magnification API (`MagSetFullscreenColorEffect`, the same engine as the built-in Windows color filters). Sharpness is sent to the monitor itself over DDC/CI (`SetVCPFeature`, VCP 0x87), like its on-screen menu.
It does **not** inject into, hook, overlay or read memory of game processes, so anti-cheat systems such as BattlEye have nothing to detect in a game.
It works on NVIDIA, AMD and Intel GPUs. (No warranty: every game's rules are its own.)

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
- Some exclusive-fullscreen games reset the ramp; keep "re-apply" enabled. Borderless windowed mode works most reliably.
- Saturation / B&W / colorblind (color filter engine) affect all monitors and are bypassed by exclusive fullscreen; use borderless windowed. They may also conflict with Windows' own color filters.
- Sharpen only works on monitors that answer DDC/CI; laptop panels usually don't.
- True vibrance (saturating only dull colors) and real image sharpening would need shader injection, so they are not included.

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

Pushing a tag like `v1.0.0` runs the GitHub Actions workflow, which builds the exe and attaches it to a release.

---

## Türkçe

**GammaDeck**, ekranın gama, ton, renk ve eğri ayarlarını değiştiren koyu temalı, oyun odaklı bir Windows aracıdır. Asıl amaç: Escape from Tarkov gibi karanlık oyunlarda tek tuşla daha aydınlık bir "gece" profiline geçmek.

- **Ayarlar:** Işık (gama, pozlama, parlaklık, kontrast, siyah noktası/seviyesi, beyaz seviyesi, gölgeler, parlak tonlar), Renk (doygunluk, sıcaklık, yeşil–magenta, ton rengi), Keskinlik (monitörün kendi ayarı, DDC/CI), Siyah & Beyaz, Renk Körlüğü. Ayrıca Eğriler ve Kanallar sekmeleri.
- **Önizleme:** Test deseni, yüklenen resim veya ekran görüntüsü üzerinde sürüklenebilir önce/sonra karşılaştırması. "Ekranda göster" kapalıyken ekran değişmez, sadece önizleme değişir. Hazır presetler: Varsayılan, Gece, Canlı, Sıcak, Sinema, Gündüz.
- **Tray paneli:** Tray simgesine sol tıklayınca açılır: aç/kapat, önizlemeli profil kutuları, ekran karartma, göz koruma, sıfırla, çıkış.
- **Doygunluk / Siyah-Beyaz / Renk Körlüğü** Windows'un renk filtresi motorunu (Magnification API) kullanır: tüm monitörleri etkiler, oyunlarda kenarlıksız pencere modu gerekir.

- **Nasıl çalışır / anti-cheat:** Sadece Windows'un `SetDeviceGammaRamp` fonksiyonuyla ekran kartının çıkış eğrisini (LUT) değiştirir. Uygulama/oyun algılama aktifken yalnızca ön plandaki pencerenin `.exe` adını (`GetForegroundWindow` + `CreateToolhelp32Snapshot` süreç listesi) okur; oyun process'ine handle bile açmaz. Oyuna enjeksiyon, hook, overlay veya bellek okuma yoktur; bu yüzden BattlEye gibi anti-cheat sistemlerinin oyunda yakalayacağı bir şey yoktur.
- **Profiller, kısayollar ve otomatik geçiş:** Varsayılan `Ctrl+Alt+1` (Masaüstü), `Ctrl+Alt+2` (Tarkov Gece), `Ctrl+Alt+0` (sıfırla). Her profile isteğe bağlı uygulama/oyun adı (örn. `EscapeFromTarkov.exe`) bağlanabilir; Alt-Tab ile çıkıldığında önceki renkler otomatik geri yüklenir. Ayarlar `%AppData%\GammaDeck\config.json` içinde.
- **GdiIcmGammaRange:** Windows güçlü eğrileri varsayılan olarak reddeder. `HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ICM` altında `GdiIcmGammaRange` = 256 (DWORD) bu sınırı kaldırır. Uygulama bunu sessizce yapmaz; yönetici onayı (UAC) isteyen bir buton sunar. Sonrasında oturumu kapatıp açın veya yeniden başlatın.
- **HDR:** HDR açıkken gama eğrisi etkisizdir; uygulama bir uyarı gösterir.
- **SmartScreen:** Exe imzalı olmadığı için "Windows bilgisayarınızı korudu / bilinmeyen yayımcı" uyarısı çıkabilir: **Ek bilgi → Yine de çalıştır**.
- Uygulama kapanırken veya çökerken orijinal ekran renklerini geri yükler.

## License

[MIT](LICENSE)
