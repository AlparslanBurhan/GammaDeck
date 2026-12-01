# GammaDeck

A small, dark, RivaTuner-style Windows tool for screen **gamma / brightness / contrast**, with profiles and global hotkeys.
The main use case: switching to a brighter "night" profile with one key so dark games (e.g. Escape from Tarkov) become visible, and back again.

UI in **English and Turkish** (switchable, defaults to the system language).

## Features

- Gamma, brightness and contrast sliders (with direct numeric input), for all channels or per channel (R / G / B), with a live curve preview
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
- Digital vibrance is not included (maybe later).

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

**GammaDeck**, ekranın gama / parlaklık / kontrast ayarını değiştiren küçük, koyu temalı (RivaTuner tarzı) bir Windows aracıdır. Asıl amaç: Escape from Tarkov gibi karanlık oyunlarda tek tuşla daha aydınlık bir "gece" profiline geçmek.

- **Nasıl çalışır / anti-cheat:** Sadece Windows'un `SetDeviceGammaRamp` fonksiyonuyla ekran kartının çıkış eğrisini (LUT) değiştirir. Uygulama/oyun algılama aktifken yalnızca ön plandaki pencerenin `.exe` adını (`GetForegroundWindow` + `CreateToolhelp32Snapshot` süreç listesi) okur; oyun process'ine handle bile açmaz. Oyuna enjeksiyon, hook, overlay veya bellek okuma yoktur; bu yüzden BattlEye gibi anti-cheat sistemlerinin oyunda yakalayacağı bir şey yoktur.
- **Profiller, kısayollar ve otomatik geçiş:** Varsayılan `Ctrl+Alt+1` (Masaüstü), `Ctrl+Alt+2` (Tarkov Gece), `Ctrl+Alt+0` (sıfırla). Her profile isteğe bağlı uygulama/oyun adı (örn. `EscapeFromTarkov.exe`) bağlanabilir; Alt-Tab ile çıkıldığında önceki renkler otomatik geri yüklenir. Ayarlar `%AppData%\GammaDeck\config.json` içinde.
- **GdiIcmGammaRange:** Windows güçlü eğrileri varsayılan olarak reddeder. `HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ICM` altında `GdiIcmGammaRange` = 256 (DWORD) bu sınırı kaldırır. Uygulama bunu sessizce yapmaz; yönetici onayı (UAC) isteyen bir buton sunar. Sonrasında oturumu kapatıp açın veya yeniden başlatın.
- **HDR:** HDR açıkken gama eğrisi etkisizdir; uygulama bir uyarı gösterir.
- **SmartScreen:** Exe imzalı olmadığı için "Windows bilgisayarınızı korudu / bilinmeyen yayımcı" uyarısı çıkabilir: **Ek bilgi → Yine de çalıştır**.
- Uygulama kapanırken veya çökerken orijinal ekran renklerini geri yükler.

## License

[MIT](LICENSE)
