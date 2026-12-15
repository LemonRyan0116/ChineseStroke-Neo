"""Train small integer unigram features and backed-off Cantonese continuation tables."""

import argparse
from collections import Counter, defaultdict
import csv
import io
from math import log2
from pathlib import Path

from build import is_han
from cns_lexicon import cns_rows
from language_data import LOCK, han_word, hk_documents, orthography, public_counts, sentence_key, sha256, verified


CANCLID = {
    "commit": "4cb67a486312e5f0f13cc842433617104d75de87",
    "sha256": "8d73cf9ba3d4371bd5de5c57ee69a15021e275508eff1a07ddbc4f0e6b4739b0",
}


def ppm(counts):
    total = sum(counts.values())
    return {key: value * 1_000_000 / total for key, value in counts.items()}


def scaled(value):
    return round(8 * log2(1 + value))


def predict(tails, order, eligible):
    if not order:
        return
    usable = {key: Counter({token: count for token, count in counts.items()
                            if len(token) == 1 or token in eligible})
              for key, counts in tails.items() if len(key) <= order}
    for key in sorted(usable, key=lambda key: (-usable[key].total(), key))[:1800]:
        main = usable[key]
        back = usable.get(key[-1], {}) if len(key) == 2 else {}
        strength = main.total()
        back_total = sum(back.values())
        # Eight pseudo-observations of one-character context smooth the sparse two-character row.
        def score(token):
            return main[token] + (8 * back.get(token, 0) / back_total if back_total else 0)
        options = sorted((word for word in main.keys() | back.keys()
                          if main[word] >= 2 or back.get(word, 0) >= 3),
                         key=lambda word: (-score(word), -len(word), word))[:12]
        if strength and options:
            yield "A\t" + key + "\t" + "\t".join(options)


def train(args):
    texts = {name: verified(args.inputs / name, record) for name, record in LOCK["training"].items()}
    simplified, variants = orthography(texts)
    alphabet = {glyph for glyph, _ in cns_rows(args.cns, is_han)}
    def canonical(token):
        return "".join(variants[glyph] if variants.get(glyph) in alphabet else glyph for glyph in token)
    def typable(token):
        return han_word(token) and all(glyph in alphabet and glyph not in simplified for glyph in token)

    chars, words, tails, seen = Counter(), Counter(), defaultdict(Counter), set()
    for held_out, tokens in hk_documents(args.hkcancor):
        key = sentence_key(tokens)
        if held_out or not key or key in seen:
            continue
        seen.add(key)
        tail = ""
        for raw in tokens:
            token = canonical(raw)
            if not typable(token):
                tail = ""
                continue
            if 2 <= len(token) <= 4:
                words[token] += 1
                for length in range(1, len(tail) + 1):
                    tails[tail[-length:]][token] += 2
            for glyph in token:
                chars[glyph] += 1
                for length in range(1, len(tail) + 1):
                    tails[tail[-length:]][glyph] += 1
                tail = (tail + glyph)[-2:]

    counts = (chars, words)
    written = tuple(public_counts(texts[name], canonical) for name in ("wordshk-chars.csv", "wordshk-words.csv"))
    existing = {fields[1] for line in args.base_model.read_text(encoding="utf-8").splitlines()
                if (fields := line.split("\t"))[0] == "P"}
    vetted = set()
    if args.canclid:
        entries = csv.DictReader(io.StringIO(verified(args.canclid, CANCLID)))
        vetted = {canonical(row["char"]) for row in entries}
    rows = [f"neo-ranking-v1\t{args.frequency}\t{args.exact_bonus}\t{args.context_boost}"]
    for index, (spoken, written_count) in enumerate(zip(counts, written)):
        a, b = ppm(spoken), ppm(written_count)
        limit = 8192 if index == 0 else 4096
        scores = {}
        for token in a.keys() | b.keys():
            if typable(token) and (len(token) == 1 if index == 0 else 2 <= len(token) <= 4):
                # Normalize separately to avoid rewarding a source for having more raw text.
                score = scaled((args.spoken_weight * a.get(token, 0) + b.get(token, 0)) /
                               (1 + args.spoken_weight))
                if score:
                    scores[token] = score + (6 if index and token in vetted else 0)
        selected = sorted(scores, key=lambda token: (-scores[token], token))[:limit]
        rows.extend(f"F\t{token}\t{scores[token]}" for token in selected)
        if index and not args.searchable_continuations:
            existing.update(selected)
    rows.extend(predict(tails, args.order, existing))
    payload = ("\n".join(rows) + "\n").encode("utf-8")
    args.output.write_bytes(payload)
    print(f"{len(seen)} training sentences; {len(rows) - 1} model rows; {len(payload)} bytes; {sha256(payload)}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("inputs", "hkcancor", "cns", "base-model", "output"):
        parser.add_argument("--" + name, type=Path, required=True)
    parser.add_argument("--canclid", type=Path)
    parser.add_argument("--searchable-continuations", action="store_true", help="Restrict learned phrases to the searchable base vocabulary.")
    parser.add_argument("--spoken-weight", type=int, choices=(0, 1, 2, 4), default=2)
    parser.add_argument("--frequency", type=int, choices=(0, 1), default=1)
    parser.add_argument("--exact-bonus", type=int, choices=(32, 48, 64, 80), default=64)
    parser.add_argument("--context-boost", type=int, choices=(0, 16, 24, 32), default=24)
    parser.add_argument("--order", type=int, choices=(0, 1, 2), default=2)
    train(parser.parse_args())


if __name__ == "__main__":
    main()
