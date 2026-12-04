import argparse
import gzip
import base64
import hashlib
import io
import json
import os
from pathlib import Path
import subprocess
import tempfile
from urllib.request import Request, urlopen


ROOT = Path(__file__).resolve().parents[1]
SOURCE_BLOB = "5a4a49a825d40d85709b197caade546f192a5bde"
TO_NEO = str.maketrans("hspnz", "uiojk")
HAN_RANGES = (
    (0x3400, 0x4DBF), (0x4E00, 0x9FFF), (0xF900, 0xFAFF),
    (0x20000, 0x2A6DF), (0x2A700, 0x2EE5F), (0x2F800, 0x2FA1F),
    (0x30000, 0x3347F),
)


def is_han(text):
    return len(text) == 1 and any(start <= ord(text) <= end for start, end in HAN_RANGES)


def stroke_rows(source):
    blob = hashlib.sha1(f"blob {len(source)}\0".encode() + source).hexdigest()
    if blob != SOURCE_BLOB:
        raise SystemExit(f"Unexpected upstream Git blob: {blob}")
    text = source.decode("utf-8")
    rows = []
    seen = set()
    for line in text.split("\n...\n", 1)[1].splitlines():
        fields = line.split("\t")
        if len(fields) < 2:
            continue
        word, code = fields[:2]
        if not is_han(word) or not code or len(code) > 64 or set(code) - set("hspnz"):
            continue
        row = (word, code.translate(TO_NEO))
        if row not in seen:
            seen.add(row)
            rows.append(row)
    return rows


def build_dictionary(source, destination):
    rows = stroke_rows(source)
    print(f"Verified dictionary Git blob: {SOURCE_BLOB}")
    with destination.open("wb") as stream:
        with gzip.GzipFile(fileobj=stream, mode="wb", filename="", mtime=0) as compressed:
            with io.TextIOWrapper(compressed, encoding="utf-8", newline="\n") as writer:
                for word, code in rows:
                    writer.write(f"{word}\t{code}\n")
    print(f"Dictionary: {len({word for word, code in rows}):,} characters, {len(rows):,} unique mappings")


def main():
    parser = argparse.ArgumentParser(description="Build the Windows portable Neo executable.")
    source = parser.add_mutually_exclusive_group(required=True)
    source.add_argument("--download", action="store_true", help="Fetch the pinned upstream dictionary blob.")
    source.add_argument("stroke_table", nargs="?", type=Path, help="Path to that exact upstream dictionary.")
    parser.add_argument("--debug", action="store_true", help="Build with symbols and without optimisation.")
    parser.add_argument("--runtime-diagnostics", action="store_true", help="Build a fixture-only binary with an explicit synthetic host guard.")
    parser.add_argument("--output-dir", type=Path, default=ROOT, help="Write the EXE to an isolated output directory.")
    args = parser.parse_args()
    if args.download:
        request = Request(
            "https://api.github.com/repos/rime/rime-stroke/git/blobs/" + SOURCE_BLOB,
            headers={"Accept": "application/vnd.github+json", "User-Agent": "T9-Stroke-Neo-build"},
        )
        with urlopen(request, timeout=30) as response:
            data = json.loads(response.read(8 * 1024 * 1024))
        if data.get("encoding") != "base64" or data.get("sha") != SOURCE_BLOB:
            raise SystemExit("Unexpected GitHub blob response")
        source = base64.b64decode(data["content"])
    else:
        source = args.stroke_table.read_bytes()

    compiler = Path(os.environ["SystemRoot"]) / "Microsoft.NET/Framework64/v4.0.30319/csc.exe"
    if not compiler.is_file():
        compiler = Path(os.environ["SystemRoot"]) / "Microsoft.NET/Framework/v4.0.30319/csc.exe"

    output_dir = args.output_dir.resolve()
    output_dir.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="t9-neo-build-", dir=output_dir) as directory:
        data = Path(directory) / "strokes.gz"
        build_dictionary(source, data)
        language = ROOT / "native/language"
        model = (language / "model.tsv").read_bytes().replace(b"\r\n", b"\n")
        if not model.startswith(b"neo-language-v1\n") or len(model) > 256 * 1024:
            raise SystemExit("Invalid language model version or size")
        print(f"Language model SHA-256: {hashlib.sha256(model).hexdigest()}")
        packed_model = Path(directory) / "language.gz"
        with packed_model.open("wb") as stream:
            with gzip.GzipFile(fileobj=stream, mode="wb", filename="", mtime=0) as compressed:
                compressed.write(model)
        licenses = Path(directory) / "licenses.txt"
        licenses.write_text("\n\n".join(path.read_text(encoding="utf-8-sig") for path in (
            ROOT / "native/Rime-Stroke-LICENSE.txt", language / "OpenCC-LICENSE.txt",
            language / "HKCanCor-LICENSE.txt")), encoding="utf-8", newline="\n")
        output = output_dir / ("T9-Stroke-Neo-0.5.5-portable" + ("-debug" if args.debug else "")
                               + ("-runtime-diagnostics" if args.runtime_diagnostics else "") + ".exe")
        wpf = compiler.parent / "WPF"
        subprocess.run(
            [
                str(compiler), "/nologo", "/target:winexe", "/platform:anycpu",
                *(["/debug:full", "/optimize-"] if args.debug else ["/debug-", "/optimize+"]),
                *(["/define:NEO_RUNTIME_DIAGNOSTICS"] if args.runtime_diagnostics else []),
                "/warnaserror+", "/codepage:65001", f"/out:{output}",
                f"/win32manifest:{ROOT / 'native/app.manifest'}",
                f"/win32icon:{ROOT / 'native/neo.ico'}",
                "/reference:System.Windows.Forms.dll", "/reference:System.Drawing.dll",
                *[f"/reference:{wpf / dll}" for dll in ("UIAutomationClient.dll", "UIAutomationTypes.dll", "WindowsBase.dll")],
                f"/resource:{data},StrokeDictionary",
                f"/resource:{packed_model},LanguageData",
                f"/resource:{licenses},StrokeLicense",
                f"/resource:{ROOT / 'native/THIRD_PARTY_NOTICES.md'},StrokeNotices",
                f"/resource:{ROOT / 'native/neo.ico'},NeoIcon",
                str(ROOT / "native/HongKongVocabulary.cs"),
                str(ROOT / "native/TypingHistory.cs"),
                *[f"/resource:{ROOT / 'native/brand' / ('neo-' + state + '.ico')},NeoTray.{state}"
                  for state in ("active", "english", "paused")],
                *[f"/resource:{ROOT / 'native/brand' / ('neo-' + state + '-16.png')},NeoTrayMenu.{state}"
                  for state in ("active", "english", "paused")],
                str(ROOT / "native/NeoAppearance.cs"),
                str(ROOT / "native/NeoSettings.cs"),
                f"/resource:{ROOT / 'LICENSE'},NeoLicense",
                str(ROOT / "native/NeoButton.cs"),
                str(ROOT / "native/NeoPreferences.cs"),
                str(ROOT / "native/PortableInput.cs"),
                str(ROOT / "native/PortableSmoke.cs"),
                str(ROOT / "native/RankAudit.cs"),
                str(ROOT / "native/StrokeDictionary.cs"), str(ROOT / "native/Program.cs"),
            ],
            check=True,
        )
    print(output)


if __name__ == "__main__":
    main()
