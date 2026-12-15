"""Transcode frozen statistical checkpoints; this process does not fit a model."""
import argparse
from array import array
import gzip
import hashlib
import json
from pathlib import Path
import struct
import sys

DOMAINS = ("daily", "literary", "mixed", "professional", "public", "tech", "written", "yue")
MODES = ("char", "word", "phrase")
MAGIC = b"NLV3"
MAX_BYTES = 64 * 1024 * 1024


def digest(path):
    with path.open("rb") as f:
        return hashlib.file_digest(f, "sha256").hexdigest()


def read(path):
    with gzip.open(path, "rt", encoding="utf-8") as f:
        return json.load(f)


def transcode(v3, v2, config, out):
    if sys.byteorder != "little":
        raise ValueError("This packer expects a little-endian host")
    shared, experts = v3["shared"], v3["experts"]
    if v3["format"] != "neo-balanced-ngram-v3" or v2["format"] != "neo-bounded-association-tables-v1":
        raise ValueError("Unexpected checkpoint format")
    models = [shared] + [experts[name] for name in DOMAINS]
    tables = [(model[mode + "_ctx"], model[mode + "_base"]) for model in models for mode in MODES]
    tables.extend((v2[mode + "_contexts"], v2[mode + "_base"]) for mode in ("char", "word"))
    tables.append((v2["tail_contexts"], []))
    tokens = set(shared["domain_words"])
    for rows, base in tables:
        tokens.update(base)
        for key, items in rows.items():
            tokens.update(key.split("\x1f"))
            tokens.update(items)
    words = sorted(tokens)
    ids = {term: i for i, term in enumerate(words, 1)}
    offsets = array("I", [0])
    strings = bytearray()
    for word in words:
        strings.extend(word.encode("utf-8"))
        offsets.append(len(strings))

    share, temperature = config["mixed_profile_validated"]
    gate, old_share = config["yue_guard_validated"]
    if old_share != 1.0:
        raise ValueError("The frozen v2 Cantonese gate must use the exclusive fallback")
    header = struct.pack("<4sI3d8d", MAGIC, len(words), share, temperature, gate,
                         *(v3["domain_prior"][name] for name in DOMAINS))
    with out.open("wb") as stream:
        stream.write(header)
        stream.write(offsets.tobytes())
        stream.write(strings)
        # One dense row per observed shared word. Absence of the row is equivalent to zero evidence.
        counts = shared["domain_words"]
        stream.write(struct.pack("<10I", len(counts), shared["domain_tokens"],
                                 *(experts[name]["domain_tokens"] for name in DOMAINS)))
        evidence = array("I")
        for term in sorted(counts, key=ids.__getitem__):
            evidence.extend((ids[term], counts[term], *(experts[name]["domain_words"].get(term, 0)
                                                       for name in DOMAINS)))
        stream.write(evidence.tobytes())
        for rows, base in tables:
            index, values = array("I"), array("I")
            keys = [(tuple(ids[t] for t in key.split("\x1f")), seq) for key, seq in rows.items()]
            entries = sorted(((key[0], key[1]) if len(key) == 2 else (0, key[0]), seq) for key, seq in keys)
            for (first, last), seq in entries:
                index.extend((first, last, len(values)))
                values.extend(ids[t] for t in seq)
            index.extend((0, 0, len(values)))
            stream.write(struct.pack("<3I", len(entries), len(base), len(values)))
            stream.write(array("I", (ids[t] for t in base)).tobytes())
            stream.write(index.tobytes())
            stream.write(values.tobytes())
        if stream.tell() > MAX_BYTES:
            raise ValueError("Compact language pack exceeded its format budget")
    return len(words), len(tables), len(counts)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("v3", "v2", "config", "out"):
        parser.add_argument(name, type=Path)
    args = parser.parse_args()
    config = json.loads(args.config.read_text(encoding="utf-8"))
    vocabulary, tables, evidence = transcode(read(args.v3), read(args.v2), config, args.out)
    print(json.dumps({"schema": MAGIC.decode(), "bytes": args.out.stat().st_size,
                      "sha256": digest(args.out), "v3_sha256": digest(args.v3), "v2_sha256": digest(args.v2),
                      "config_sha256": digest(args.config), "tokens": vocabulary, "tables": tables,
                      "evidence_rows": evidence}, indent=2))


if __name__ == "__main__":
    main()
