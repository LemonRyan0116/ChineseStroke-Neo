# Building and testing Neo

Download the separate Windows x64 Portable ZIP and Source ZIP from the v0.7.0-beta.1 release. Extract them next to each other as `Portable` and `Source`. Follow `Source/REBUILD.md` to rebuild both managed executables using the frozen V3 and INT8 sidecars. The matching managed Runtime checkpoint is `5872d21f50652b0cc06619beaadc1820ff2e95f9`.

The runtime and diagnostics self-tests exercise inference, fallback, settings and candidate behavior. Isolated Windows Edit and WPF text fields exercise keyboard routing. See the [host compatibility table](PORTABLE-COMPATIBILITY.md) for owner observations and limits. PERF-002 remains open for long-session private memory growth.

[Third-party notices](releases/REDISTRIBUTION.md) · [Source and binaries](https://github.com/LemonRyan0116/ChineseStroke-Neo/releases/tag/v0.7.0-beta.1)
