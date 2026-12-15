"""Join the pinned official CNS11643 strokes and Unicode mapping archives."""
from collections import Counter, defaultdict
from hashlib import sha256
import re
from zipfile import ZipFile

ARCHIVES = {
    "Properties.zip": "3d56ef14cc8099893245dac58fe4718d2fa64812b9159352a98a4588ad3efa5c",
    "MapingTables.zip": "4502fcf7b433d679dee51127298929543ec7f4aa99be93cd219df1552bc3d2bf",
}
MAPPINGS = tuple("Unicode/CNS2UNICODE_Unicode " + plane + ".txt" for plane in ("BMP", "2", "3", "15"))
POSITION = re.compile(r"([1-9][0-9]*)-([2-7][0-9A-F])([2-7][0-9A-F])")
TO_NEO = str.maketrans("12345", "uiojk")


def position(value):
    plane, row, cell = POSITION.fullmatch(value).groups()
    key = int(plane), int(row, 16), int(cell, 16)
    if not all(0x21 <= component <= 0x7e for component in key[1:]):
        raise ValueError("Invalid CNS position: " + value)
    return key


def records(archive, name):
    data = archive.read(name)
    print(f"{name}: {sha256(data).hexdigest()} ({archive.getinfo(name).date_time})")
    for row in data.decode("ascii").splitlines():
        key, value = row.split("\t")
        yield position(key), value


def cns_rows(directory, is_han):
    return [(glyph, digits.translate(TO_NEO)) for _, glyph, digits in cns_keyed_rows(directory, is_han)]


def cns_keyed_rows(directory, is_han):
    for name, expected in ARCHIVES.items():
        if sha256((directory / name).read_bytes()).hexdigest() != expected:
            raise ValueError("Unexpected official archive SHA-256: " + name)
    by_position = defaultdict(set)
    with ZipFile(directory / "MapingTables.zip") as archive:
        for name in MAPPINGS:
            for key, codepoint in records(archive, name):
                glyph = chr(int(codepoint, 16))
                if is_han(glyph):
                    by_position[key].add(glyph)

    stats = Counter()
    pairs = set()
    result = []
    with ZipFile(directory / "Properties.zip") as archive:
        for key, digits in sorted(records(archive, "CNS_strokes_sequence.txt")):
            if not re.fullmatch(r"[1-5]{1,64}", digits):
                stats["invalid stroke sequence"] += 1
                continue
            if key not in by_position:
                stats["no Han mapping"] += 1
                continue
            for glyph in sorted(by_position[key]):
                row = glyph, digits
                if row in pairs:
                    stats["duplicate pair"] += 1
                else:
                    pairs.add(row)
                    result.append((key, glyph, digits))
    print("CNS exclusions:", dict(stats))
    return result
