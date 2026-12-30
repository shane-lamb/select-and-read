# Select and Read

Press a hotkey, drag a box over anything on screen, and the text inside it is read aloud.

Fully offline — Windows' own OCR and speech engines do the work, so there is no API key,
no per-use cost, no network, and nothing from your screen ever leaves the machine.

| | |
|---|---|
| **Read a selection** | `Alt+Space` |
| **Pause or resume** | `Alt+V` |
| **Replay the last reading** | `Alt+V`, once it has finished |
| **Stop reading** | `Esc` |
| **Cancel a selection** | `Esc`, or right-click |

Hotkeys are configurable in Settings.

Recognised text is also copied to the clipboard.

Requires Windows 10 1809 or later, or Windows 11. **Single monitor only** — the overlay
covers the primary display, so selections can only be drawn there. See [SPEC.md](SPEC.md)
for the full design and the reasoning behind it.

## Download

Grab `SelectAndRead-v<n>-setup.exe` from the
[latest release](https://github.com/shane-lamb/select-and-read/releases/latest) and run it.
It installs to `%LOCALAPPDATA%\Programs\SelectAndRead`, adds a Start menu entry, and starts
the app — look for the tray icon.

The app is self-contained, so there is no .NET runtime to install either. Running the
installer again upgrades in place, and *Add or remove programs* uninstalls it. Your settings
live in `%APPDATA%\SelectAndRead` and survive both.


Unsigned binaries trigger a SmartScreen warning on first run: *More info → Run anyway*.

## Building

```bash
dotnet build
```

Publish a single self-contained `.exe` (no .NET runtime install needed on the target):

```bash
dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=true
```

For ARM64 Windows, use `-r win-arm64` (~147 MB). Do not enable trimming — it breaks
WinForms' reflection over designer types.

The build works from macOS and Linux as well as Windows (`EnableWindowsTargeting` in the
csproj), which is useful for compile-checking, though the app itself only runs on Windows.

Unsigned binaries trigger a SmartScreen warning on first run: *More info → Run anyway*.

## Cutting a release

The version is a single integer in `SelectAndRead.csproj`, and bumping it *is* the release
process:

```xml
<Version>2</Version>
```

Commit that to `main` and [the release workflow](.github/workflows/release.yml) runs the
tests, publishes a self-contained `win-x64` exe, wraps it in the
[Inno Setup installer](installer/SelectAndRead.iss) and attaches
`SelectAndRead-v2-setup.exe` to a new `v2` release. A push to `main` that does not change
the version is skipped, so there is no risk in pushing ordinary commits. The running version
is shown at the bottom of the tray menu.

## Deploying to the test VM

Development happens on a Mac, so the app is exercised in a VMware Fusion Windows 11 ARM64
VM. One command builds it, pushes it to the guest, and starts it there with its tray icon
and hotkeys live:

```bash
./tests/vm/deploy.sh --run
```

Without `--run` the same command deploys and runs the OCR fixtures instead; `--no-build`
skips the publish and reuses the existing binary, and combines with either mode:

```bash
./tests/vm/deploy.sh --no-build --run
```

Stop it again with:

```bash
./tests/vm/deploy.sh --stop
```

**A successful `--run` looks like nothing happened.** The app has no window — it is a tray
utility, and on a stock Windows 11 taskbar a new tray icon goes into the overflow behind the
`^` chevron rather than being shown. The single-file exe also takes a few seconds to unpack
before the process even exists, so an immediate `tasklist` finds nothing. The script waits
for the process and prints its PID and session, which is the thing to trust; press
`Alt+Space` in the guest to confirm it is actually listening.

The script expects the VM to be **already running, started from the Fusion window** — it
deliberately will not start it for you, because `vmrun start` takes ownership away from the
Fusion UI and leaves the VM showing as locked. Override the location with `VMX=...`. It
needs VMware Tools running in the guest and two passwords in the login keychain (the VM is
encrypted, so there is one for the encryption and one for the Windows account); it prints
the `security add-generic-password` lines if either is missing. It always kills a stranded
`SelectAndRead.exe` before copying, since a running binary cannot be overwritten and a
leftover overlay contaminates the next capture.

There are three more modes, all of which keep the passwords in the keychain rather than on
a command line:

```bash
./tests/vm/deploy.sh --shot guest.png        # screenshot the guest, overlay and all
./tests/vm/deploy.sh --exec 'tasklist /NH'   # run one command, print its output
./tests/vm/deploy.sh --force-copy            # re-copy the exe even if unchanged
```

Driving the VM by hand has ten traps that each produce a convincing false diagnosis — four
of them in how `vmrun` mangles a guest command line. They are written up in
[tests/vm/README.md](tests/vm/README.md); read it first.

## Testing

The text normalisation logic is pure and runs anywhere:

```bash
dotnet test tests/TextCleaner.Tests
```

These CLI checks need Windows but don't require the interactive selection loop:

```bash
SelectAndRead.exe --ocr-file image.png
```

```bash
SelectAndRead.exe --speak "hello there"
```

```bash
SelectAndRead.exe --capture-to out.png
```

```bash
SelectAndRead.exe --freeze-to screen.png
```

`--freeze-to` saves the raw capture with no overlay, which separates "the capture is wrong"
from "the overlay or crop is wrong". `--capture-to` reports *why* a selection was cancelled.

If you have the Fusion VM set up, `./tests/vm/deploy.sh` builds, deploys and runs the
fixtures in one step — see [Deploying to the test VM](#deploying-to-the-test-vm) above.

`tests/fixtures/` holds OCR images with expected output — see the
[fixtures README](tests/fixtures/README.md) for how to run them all. Every expectation is
now measured output from Windows 11, not a prediction.

### If you hear the reading but see no word marks

Run these in PowerShell with the Start menu closed, using the updated build:

```powershell
$app = "$env:LOCALAPPDATA\Programs\SelectAndRead\SelectAndRead.exe"
& $app --speak "One two three four five" | Out-Host
& $app --highlight-metrics --desktop | Out-Host
```

The first test speaks but doesn't draw. Check that `highlight enabled` is `True` and
both `word cues` and `word transitions` are nonzero. If there are no cues, try a different
Windows voice in Settings. The second test draws without speaking and compares the actual
desktop pixels with the expected mark. `placed` and `inverted` should both be `True`.
Neither test saves a screenshot or sends anything to the cloud.

### Manual checklist

Still unverified — the VM cannot provide these.

- [ ] `Esc` during selection, during recognition, and during speech.
- [ ] Capture hotkey pressed again mid-read — should stop and start a new selection.
- [ ] Launch while another app already owns the hotkey — expect a tray balloon naming it.
- [ ] Clipboard contains the recognised text after a capture.
- [ ] Drag over protected video content — expect the documented black-capture behaviour.
- [ ] Second launch of the app surfaces Settings rather than starting a second instance.
- [ ] Time from mouse-up to the first spoken word (target ~700 ms).

## Known limitations

These are design decisions rather than open bugs; each is argued in the spec.

- **Start can cover the word mark.** The app raises the mark above ordinary always-on-top
  windows, but Windows can put shell surfaces such as Start above it. (SPEC 16.4)
- **Protected content captures as black.** DRM-protected video is blocked from capture by
  the OS. The app reports "Capture failed" rather than reading nonsense. (SPEC 3.1)
- **Multi-column text is reordered.** The engine reads the whole left column, then the
  whole right — better than interleaving, but still wrong for a passage that spans columns.
  Select one column at a time. (SPEC 6.1)
- **Voice quality depends on what is installed.** The app prefers a "Natural" voice when
  one is present and falls back to the system default. A stock Windows 11 install was
  measured as having only David, Zira and Mark — no natural voices — so the fallback is the
  normal path, not the exception. Add better voices under Settings → Accessibility →
  Narrator. (SPEC 7.2)
- **Single monitor only.** The overlay covers the primary display and nothing else; on a
  multi-monitor machine, secondary displays cannot be selected from. A deliberate scope
  decision. (SPEC 1.2)
- **Windows 10 support is by API compatibility, not testing.** Apple Silicon can only
  virtualise Windows 11 ARM64, so there is no Windows 10 machine to test on; every API used
  exists in 1809. (SPEC 13.1)

## Settings

Right-click the tray icon → *Settings*. Stored at
`%APPDATA%\SelectAndRead\config.json`, which you can also edit directly.

Hotkeys, OCR language, voice, speaking rate, upscale-before-OCR, copy-to-clipboard, and
start-with-Windows.

Two notes on the defaults:

- **Function keys** are the defaults deliberately. `Ctrl+Alt+<letter>` collides with AltGr
  on international layouts, and `Ctrl+Shift+<letter>` steals shortcuts that applications
  commonly use.
- **Upscale before OCR** is on because Windows OCR is markedly weaker on small UI text. It
  is not applied blindly: the app measures the actual glyph height first and skips
  enlargement for text that is already large enough, because upscaling text the engine
  reads cleanly makes it *worse*. Turn the setting off entirely when diagnosing a bad
  recognition — `--ocr-file` reports the measured glyph height and chosen scale.
