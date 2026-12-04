# ChineseStroke Neo

![ChineseStroke Neo, Windows portable Public Beta](docs/media/release/hero.svg)

[繁體中文](README.md) · [Release readiness (繁體中文)](docs/RELEASE-READINESS.md)

ChineseStroke Neo is a portable Windows stroke input tool for Hong Kong Traditional Chinese and Cantonese. Composition, candidates, stroke lookup, and learning run locally. The interface uses Graphite & Jade and supports light and dark themes and configurable bindings.

**Latest v0.6.0-beta.1 · Public Beta**

[Full Windows ZIP](https://github.com/LemonRyan0116/ChineseStroke-Neo/releases/download/v0.6.0-beta.1/ChineseStroke-Neo-0.6.0-beta.1-Windows.zip) · [Neo.exe](https://github.com/LemonRyan0116/ChineseStroke-Neo/releases/download/v0.6.0-beta.1/Neo.exe) · [Release notes](https://github.com/LemonRyan0116/ChineseStroke-Neo/releases/tag/v0.6.0-beta.1)

## One-minute tutorial

![Five strokes and default keys](docs/media/release/five-strokes.svg)

Extract the ZIP, double-click `Neo.exe`, focus an ordinary text field, and press **O → J → 1** to type **人**. Try **十** with `U I` or **口** with `I K U`, then use the displayed candidate number. `L` matches one wildcard stroke, `P` opens punctuation, `Space` advances the page, `Enter` commits, `Esc` cancels, and `Backspace` removes a stroke. Tap `Shift` to switch languages or use `Ctrl+Alt+J` to pause or resume input.

![Candidates rendered by the native WinForms interface](docs/media/release/runtime-candidate.png)

## Compatibility and privacy

A physical keyboard verified ordinary text submission and password-field rejection in an isolated standard Win32 fixture. WhatsApp Desktop remains unsupported. Steam has no verified result. Physical cross-app input and mixed DPI await further testing. **NEO-PERF-002 remains P0/Open** for long-session memory growth.

Ordinary writable mode saves changed product preferences in the executable directory. Personal learning stays in memory by default. Choose `--portable-write` explicitly to allow learning storage, `--read-only` or `--session-only` to prevent writes, or `--no-learning` to disable learning and skip reading its file.

## Build and licenses

The full Windows ZIP contains corresponding source, pinned data, attribution, SHA-256, and offline rebuild instructions. Neo's original code is [MIT](LICENSE). See [rebuild and verification](docs/RELEASE-READINESS.md) and [data terms](native/CNS11643-NOTICES.md).

The official CNS dictionary has fewer rare and alternate codes. The executable's About page retains a local-review label. GitHub identifies the actual public beta channel.
