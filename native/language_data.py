"""Build or check the bounded Neo language resource. Evaluation preparation is separate."""

import argparse
from collections import Counter, defaultdict
import csv
import hashlib
import io
import json
from pathlib import Path
import re
from unicodedata import normalize

from build import is_han, stroke_rows
from cns_lexicon import cns_rows


LANGUAGE = Path(__file__).with_name("language")
LOCK = json.loads((LANGUAGE / "sources.json").read_text(encoding="utf-8"))
CHARACTERS, PHRASES, CONTEXTS, FOLLOWERS = 3072, 1536, 1024, 8
HONG_KONG = set("台后干只里么佢哋啲嘅咗喺嚟唔冇攞嘢睇嗰㗎𨋢")
AUTHORED = {"英雄聯盟"}


def sha256(data):
    return hashlib.sha256(data).hexdigest()


def verified(path, record):
    data = path.read_bytes()
    if sha256(data) != record["sha256"]:
        raise ValueError(f"Pinned input hash does not match: {path.name}")
    return data.decode("utf-8-sig")


def han_word(word):
    return bool(word) and all(is_han(glyph) for glyph in word)


def hk_documents(directory):
    files = {path.name: path.read_bytes() for path in sorted(directory.glob("FC-*"))}
    summary = "".join(f"{name}\t{sha256(data)}\n" for name, data in files.items())
    pinned = LOCK["hkcancor"]
    if len(files) != pinned["files"] or sha256(summary.encode("utf-8")) != pinned["tree_sha256"]:
        raise ValueError("HKCanCor document set does not match the pinned UTF-8 tree")
    for name, data in files.items():
        # Keep split recording parts, e.g. FC-005a/b, on the same side.
        group = int(re.match(r"^FC-R?(\d+)", name)[1])
        tokens = None
        for raw in data.decode("utf-8-sig").splitlines():
            line = raw.strip()
            if line == "<sent_tag>":
                tokens = []
            elif line == "</sent_tag>" and tokens is not None:
                if tokens:
                    yield group % 5 == 0, tuple(tokens)
                tokens = None
            elif tokens is not None and line:
                form, separator, _ = line.partition("/")
                tokens.append(normalize("NFC", form) if separator and form else "|")


def treebank_sentences(contents):
    tokens = []
    for line in contents.splitlines() + [""]:
        if not line:
            if tokens:
                yield tuple(tokens)
                tokens = []
        elif not line.startswith("#"):
            columns = line.split("\t")
            if columns[0].isdigit():
                tokens.append(normalize("NFC", columns[1]))


def sentence_key(tokens):
    # Match even where tokenization differs. Sentence punctuation is not identifying.
    return "".join(glyph for token in tokens for glyph in token if is_han(glyph))


def orthography(texts):
    def mapping(name):
        return dict(line.split("\t") for line in texts[name].splitlines() if line and not line.startswith("#"))

    st = mapping("STCharacters.txt")
    ts = mapping("TSCharacters.txt")
    hk = {word: choices.split() for word, choices in mapping("HKVariants.txt").items()}
    hk_targets = {glyph for choices in hk.values() for glyph in choices}
    traditional = set(ts) | hk_targets | HONG_KONG
    simplified = {word for word, choices in st.items()
                  if is_han(word) and word not in traditional and word not in choices.split()}
    variants = {a: choices[0] for a, choices in hk.items()
                if is_han(a) and len(choices) == 1 and is_han(choices[0]) and a not in hk_targets}
    return simplified, variants


def public_counts(contents, canonical):
    rows = csv.reader(io.StringIO(contents, newline=""))
    if next(rows, [""])[0] != "Source":
        raise ValueError("Expected the Words.hk public frequency export")
    counts = Counter()
    for row in rows:
        if len(row) != 2 or not row[1].isascii() or not row[1].isdigit() or not han_word(row[0]):
            continue
        word = canonical(row[0])
        counts[word] = max(counts[word], int(row[1]))
    return counts


def blend(spoken, written):
    # Fixed-point per million. Do not add raw counts from sources of different sizes.
    spoken_total, written_total = sum(spoken.values()), sum(written.values())
    return {word: (2_000_000 * spoken[word] // spoken_total + 1_000_000 * written[word] // written_total)
            for word in spoken.keys() | written.keys()}


def top(scores, limit):
    return sorted(scores, key=lambda word: (-scores[word], word))[:limit]


def build(args):
    texts = {name: verified(args.inputs / name, record) for name, record in LOCK["training"].items()}
    simplified, variants = orthography(texts)
    codes = {}
    rows = cns_rows(args.cns, is_han) if args.cns else stroke_rows(args.stroke.read_bytes())
    for word, code in rows:
        codes.setdefault(word, code)

    def canonical(word):
        return "".join(variants.get(glyph, glyph) if variants.get(glyph) in codes else glyph
                       for glyph in normalize("NFC", word))

    def typable(word):
        return all(glyph in codes and glyph not in simplified for glyph in word)

    spoken_chars, spoken_words, contexts = Counter(), Counter(), defaultdict(Counter)
    seen = set()
    for held_out, tokens in hk_documents(args.hkcancor):
        if held_out:
            continue
        key = sentence_key(tokens)
        if not key or key in seen:
            continue
        seen.add(key)
        tail = ""
        for raw in tokens:
            token = canonical(raw)
            if not han_word(token) or not typable(token):
                tail = ""
                continue
            spoken_chars.update(token)
            if 2 <= len(token) <= 4:
                spoken_words[token] += 1
            if tail and len(token) <= 4:
                contexts[tail[-1:]][token] += 1
                if len(tail) == 2:
                    contexts[tail][token] += 1
            tail = (tail + token)[-2:]

    written_chars = public_counts(texts["wordshk-chars.csv"], canonical)
    written_words = public_counts(texts["wordshk-words.csv"], canonical)
    char_scores = {word: score for word, score in blend(spoken_chars, written_chars).items()
                   if len(word) == 1 and typable(word) and score}
    phrase_scores = {word: score for word, score in blend(spoken_words, written_words).items()
                     if 2 <= len(word) <= 4 and typable(word) and score and
                     (spoken_words[word] >= 2 or written_words[word] >= 3) and
                     sum(len(codes[glyph]) for glyph in word) <= 64}
    if not all(typable(word) and sum(len(codes[glyph]) for glyph in word) <= 64 for word in AUTHORED):
        raise ValueError("Authored phrase cannot be represented by the pinned stroke table")
    phrases = sorted(AUTHORED) + top({word: score for word, score in phrase_scores.items() if word not in AUTHORED},
                                     PHRASES - len(AUTHORED))
    phrase_set = set(phrases)
    eligible = {tail: {word: count for word, count in followers.items()
                       if count >= 2 and (len(word) == 1 or word in phrase_set)}
                for tail, followers in contexts.items()}
    tails = top({tail: sum(followers.values()) for tail, followers in eligible.items() if followers}, CONTEXTS)
    rows = ["neo-language-v1"]
    rows.extend(f"C\t{word}" for word in top(char_scores, CHARACTERS))
    rows.extend(f"S\t{word}" for word in sorted(simplified & codes.keys()))
    rows.extend(f"V\t{word}" for word in sorted(variants.keys() & codes.keys()) if word not in simplified)
    rows.extend(f"P\t{word}\t{''.join(codes[glyph] for glyph in word)}" for word in phrases)
    rows.extend(f"A\t{tail}\t" + "\t".join(top(eligible[tail], FOLLOWERS)) for tail in sorted(tails))
    return ("\n".join(rows) + "\n").encode("utf-8")


def prepare_evaluation(args):
    training = set()
    held_out = []
    for test, tokens in hk_documents(args.hkcancor):
        if test:
            held_out.append(tokens)
        elif key := sentence_key(tokens):
            training.add(key)
    tests = {"hkcancor-held-out": held_out}
    for name, record in LOCK["evaluation"].items():
        tests["ud-cantonese-hk"] = treebank_sentences(verified(args.inputs / name, record))
    args.output.mkdir(parents=True, exist_ok=False)
    for name, sentences in tests.items():
        seen = set(training)
        with (args.output / f"{name}.tsv").open("w", encoding="utf-8", newline="\n") as out:
            for sentence in sentences:
                key = sentence_key(sentence)
                if key and key not in seen:
                    seen.add(key)
                    # Boundary markers break context. They are neither keystrokes nor targets.
                    out.write("\t".join(token if han_word(token) else "|" for token in sentence) + "\n")
        print(f"{name}: {len(seen) - len(training)} unique sentences, exact Han-text overlap removed")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)
    for name in ("build", "evaluation"):
        mode = commands.add_parser(name)
        mode.add_argument("--inputs", type=Path, required=True)
        mode.add_argument("--hkcancor", type=Path, required=True, help="Pinned data/utf8 directory")
        mode.add_argument("--output", type=Path, required=True)
    source = commands.choices["build"].add_mutually_exclusive_group(required=True)
    source.add_argument("--stroke", type=Path)
    source.add_argument("--cns", type=Path)
    commands.choices["build"].add_argument("--check", action="store_true")
    args = parser.parse_args()
    if args.command == "evaluation":
        prepare_evaluation(args)
        return
    result = build(args)
    if args.check:
        if args.output.read_bytes().replace(b"\r\n", b"\n") != result:
            raise SystemExit("Language model does not reproduce the checked-in resource")
    else:
        with args.output.open("xb") as stream:
            stream.write(result)
    print(f"Language model: {len(result)} bytes, SHA-256 {sha256(result)}")


if __name__ == "__main__":
    main()
