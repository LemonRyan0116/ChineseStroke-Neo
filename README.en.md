# ChineseStroke Neo

![ChineseStroke Neo, Windows portable local beta candidate](docs/media/release/hero.svg)

[繁體中文](README.md)

ChineseStroke Neo is a portable Windows stroke input tool for Hong Kong Traditional Chinese and Cantonese. Composition, candidates, stroke lookup, and learning run locally. The interface uses Graphite & Jade and supports light and dark themes and configurable bindings.

**v0.5.5 is the available public release.** After extracting the Windows ZIP, open `T9-Stroke-Neo-0.5.5-portable.exe`. [Public v0.5.5 release](https://github.com/LemonRyan0116/ChineseStroke-Neo/releases/tag/v0.5.5)

**v0.6.0-beta.1 is a local review candidate.** Its executable is named `Neo.exe`. The screenshots and configurable bindings below are from this candidate. Beta downloads are pending dictionary provenance review.

## One-minute tutorial

![Five strokes and default keys](docs/media/release/five-strokes.svg)

Open the public release and focus an ordinary text field. If Neo is waiting in the system tray, press `Ctrl+Alt+J` to enable it. Then press **O → J → 1** to type **人**. Try **十** with `U I` or **口** with `I K U`, then use the displayed candidate number. `L` matches one wildcard stroke, `P` opens punctuation, `Space` advances the page, `Enter` commits, `Esc` cancels, and `Backspace` removes a stroke. Tap `Shift` to switch languages or use `Ctrl+Alt+J` to pause or resume input.

![Candidates rendered by the native WinForms interface](docs/media/release/runtime-candidate.png)

## Compatibility and privacy

In local candidate testing, an isolated standard Win32 edit control accepted text and its password field was rejected. WhatsApp Desktop remains unsupported. Steam has no verified result. Physical cross-app input and mixed DPI await further testing. **NEO-PERF-002 remains P0/Open** for long-session memory growth.

In the local candidate, ordinary writable mode saves changed product preferences in the executable directory. Personal learning stays in memory by default. Choose `--portable-write` explicitly to allow learning storage, `--read-only` or `--session-only` to prevent writes, or `--no-learning` to disable learning and skip reading its file.

## Build and licenses

Build the public version from the [v0.5.5 source](https://github.com/LemonRyan0116/ChineseStroke-Neo/tree/v0.5.5) using Python 3 and the Windows .NET Framework C# compiler. See [native/build.py](native/build.py) for the current main build entry point.

Neo's original code is [MIT](LICENSE). See [third-party terms](native/THIRD_PARTY_NOTICES.md) for the upstream stroke data. The local Beta language model also uses HKCanCor (CC BY 4.0), OpenCC (Apache-2.0), and public-domain words.hk frequency tables.
