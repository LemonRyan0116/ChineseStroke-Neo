![ChineseStroke Neo — Precision in Every Stroke.](docs/media/release/hero.svg)

[**Download for Windows**](https://github.com/LemonRyan0116/ChineseStroke-Neo/releases/tag/v0.7.0-beta.1) · [Illustrated guide in Traditional Chinese](docs/QUICK-START.md) · [繁體中文](README.md)

ChineseStroke Neo is a free, open-source, offline stroke input tool for Windows. It focuses on Hong Kong Traditional Chinese and Cantonese vocabulary.

**Available now:** v0.7.0-beta.1 for Windows x64. The Portable ZIP includes offline V3 and Transformer ranking. [Release notes](docs/releases/v0.7.0-beta.1.en.md)

1. Under **Assets** on the Releases page, download the Neo ZIP with `Windows` in its filename. GitHub's Source code downloads are for developers.
2. Use **Extract All** and open the extracted folder. Double-click `Neo.exe`.
3. Open Notepad. With Neo in Chinese mode, press `O`, `J`, then `1` to type 人.

![Candidate window with 人 in the first position after O and J.](docs/assets/tutorial/candidate.png)

Use `U I O J K` for the five strokes, `1–9` and `0` for candidates, and tap `Shift` to switch between Chinese and English. [Keyboard diagram](docs/assets/tutorial/keyboard.svg)

Use direct input in a normal text field when Neo candidates appear. If candidates fail to appear in an app such as WhatsApp Desktop or Steam, try Smart Compose in a field that accepts paste. Press `Ctrl+Alt+K` or right-click Neo in the system tray and choose **Smart Compose**. Compose the text, choose **Copy and close**, then click the destination and press `Ctrl+V`. The standalone `Q` shortcut still failed in owner testing. [Compatibility and known limitations](docs/PORTABLE-COMPATIBILITY.md)

The original Neo code is [MIT-licensed](LICENSE). Data and bundled runtime components carry their own terms. [CNS11643 credits](native/CNS11643-NOTICES.md) · [Third-party notices](native/THIRD_PARTY_NOTICES.md)
