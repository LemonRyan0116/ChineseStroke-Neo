import gzip
import base64
import hashlib
import io
import json
import os
from pathlib import Path
import subprocess
import sys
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


def build_dictionary(source, destination):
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

    with destination.open("wb") as stream:
        with gzip.GzipFile(fileobj=stream, mode="wb", filename="", mtime=0) as compressed:
            with io.TextIOWrapper(compressed, encoding="utf-8", newline="\n") as writer:
                for word, code in rows:
                    writer.write(f"{word}\t{code}\n")
    print(f"Dictionary: {len({word for word, code in rows}):,} characters, {len(rows):,} unique mappings")


def main():
    if len(sys.argv) not in (2, 3) or (len(sys.argv) == 3 and sys.argv[2] != "--debug"):
        raise SystemExit("Usage: python native/build.py (--download | path-to-pinned-stroke.dict.yaml) [--debug]")

    source_arg = sys.argv[1]
    debug = len(sys.argv) == 3
    if source_arg == "--download":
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
        source = Path(source_arg).read_bytes()

    compiler = Path(os.environ["SystemRoot"]) / "Microsoft.NET/Framework64/v4.0.30319/csc.exe"
    if not compiler.is_file():
        compiler = Path(os.environ["SystemRoot"]) / "Microsoft.NET/Framework/v4.0.30319/csc.exe"

    with tempfile.TemporaryDirectory(prefix="t9-neo-build-") as directory:
        data = Path(directory) / "strokes.gz"
        build_dictionary(source, data)
        output = ROOT / ("T9-Stroke-Neo-0.5.5-portable" + ("-debug" if debug else "") + ".exe")
        wpf = compiler.parent / "WPF"
        subprocess.run(
            [
                str(compiler), "/nologo", "/target:winexe", "/platform:anycpu",
                *(["/debug:full", "/optimize-"] if debug else ["/debug-", "/optimize+"]),
                "/warnaserror+", "/codepage:65001", f"/out:{output}",
                f"/win32manifest:{ROOT / 'native/app.manifest'}",
                f"/win32icon:{ROOT / 'native/neo.ico'}",
                "/reference:System.Windows.Forms.dll", "/reference:System.Drawing.dll",
                *[f"/reference:{wpf / dll}" for dll in ("UIAutomationClient.dll", "UIAutomationTypes.dll", "WindowsBase.dll")],
                f"/resource:{data},StrokeDictionary",
                f"/resource:{ROOT / 'native/Rime-Stroke-LICENSE.txt'},StrokeLicense",
                f"/resource:{ROOT / 'native/THIRD_PARTY_NOTICES.md'},StrokeNotices",
                f"/resource:{ROOT / 'native/neo.ico'},NeoIcon",
                str(ROOT / "native/HongKongVocabulary.cs"),
                str(ROOT / "native/TypingHistory.cs"),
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
