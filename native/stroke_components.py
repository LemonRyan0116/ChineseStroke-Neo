"""Learn bounded, edge-anchored substitutions from paired CNS and Conway sequences."""

from collections import Counter, defaultdict
from dataclasses import dataclass
from hashlib import sha256
from zipfile import ZipFile

from cns_lexicon import TO_NEO, position

MAX_EXTENSION = 2500


@dataclass(frozen=True, order=True)
class Rule:
    suffix: bool
    components: tuple
    old: str
    new: str

    def apply(self, code):
        if self.suffix and code.endswith(self.old):
            return code[:-len(self.old)] + self.new
        if not self.suffix and code.startswith(self.old):
            return self.new + code[len(self.old):]
        return None


def partition(glyph):
    bucket = sha256(glyph.encode("utf-8")).digest()[0] % 10
    return "train" if bucket < 6 else "validation" if bucket < 8 else "independent"


def components(cns):
    with ZipFile(cns / "Properties.zip") as archive:
        return {position(key): tuple(value.split(",")) for key, value in
                (line.split("\t", 1) for line in archive.read("CNS_component.txt").decode("ascii").splitlines())}


def shared(left, right):
    return next((index for index, (a, b) in enumerate(zip(left, right)) if a != b), min(len(left), len(right)))


def edit_cost(left, right):
    """Small weighted OSA distance. Swaps/substitution cost 1, insertion/deletion cost 2."""
    cells = [[2 * col for col in range(len(right) + 1)]]
    for row, char in enumerate(left, 1):
        line = [2 * row]
        for col, other in enumerate(right, 1):
            cost = min(line[-1] + 2, cells[-1][col] + 2, cells[-1][col - 1] + (char != other))
            if row > 1 and col > 1 and char == right[col - 2] and other == left[row - 2]:
                cost = min(cost, cells[-2][col - 2] + 1)
            line.append(cost)
        cells.append(line)
    return cells[-1][-1]


def training_rules(rows, reference, min_support=3, max_cost=4):
    examples = defaultdict(set)
    for glyph, canonical, parts in rows:
        if partition(glyph) != "train" or len(parts) < 2:
            continue
        for alternate in reference.get(glyph, ()):
            if alternate == canonical or abs(len(alternate) - len(canonical)) > 2:
                continue
            for suffix in (False, True):
                unchanged = shared(canonical, alternate) if suffix else shared(canonical[::-1], alternate[::-1])
                if unchanged < 2:
                    continue
                old, new = (canonical[unchanged:], alternate[unchanged:]) if suffix else (
                    canonical[:-unchanged], alternate[:-unchanged])
                if not (1 <= len(old) <= 11 and 1 <= len(new) <= 11):
                    continue
                if max_cost is not None and edit_cost(old, new) > max_cost:
                    continue
                signature = parts[-2:] if suffix else parts[:2]
                examples[Rule(suffix, signature, old, new)].add(glyph)
    return [(rule, len(witnesses)) for rule, witnesses in sorted(examples.items())
            if len(witnesses) >= min_support]


def predict(rows, rules):
    indexed = defaultdict(list)
    for rule, support in rules:
        indexed[rule.suffix, rule.components].append((rule, support))
    for glyph, canonical, parts in rows:
        eligible = indexed.get((True, parts[-2:]), []) + indexed.get((False, parts[:2]), [])
        predicted = {}
        for rule, support in eligible:
            code = rule.apply(canonical)
            if code and 3 <= len(code) <= 64 and code != canonical:
                predicted[code] = max(predicted.get(code, (0, rule)), (support, rule))
        if predicted:
            yield glyph, predicted


def cns_glyphs(directory, keyed_rows):
    parts = components(directory)
    return [(glyph, digits.translate(TO_NEO), parts.get(key, ())) for key, glyph, digits in keyed_rows]


def extensions(rows, reference, known, mode):
    rules = training_rules(rows, reference)
    by_family = defaultdict(list)
    for glyph, alternatives in predict(rows, rules):
        for code in (alternatives.keys() & reference.get(glyph, set())) - known[glyph]:
            support, rule = alternatives[code]
            by_family[rule.components, rule.suffix].append((-support, len(code), glyph, code))
    # Take the first proposal from every family before the second, and so on.
    slots = sorted((depth, *choice) for proposals in by_family.values()
                   for depth, choice in enumerate(sorted(proposals)[:48]))
    budget = 1800 if mode == "expanded" else MAX_EXTENSION
    admitted = Counter()
    result = []
    for _, _, _, glyph, code in slots:
        if admitted[glyph] >= 2:
            continue
        admitted[glyph] += 1
        result.append((glyph, code))
        if len(result) == budget:
            break
    evidence = {glyph for glyph, _ in result}
    if mode == "expanded":
        for glyph, _, _ in rows:
            if glyph in evidence:
                continue
            seen = known[glyph]
            if len(seen) < 2:  # Prefer extending glyphs with established alternate conventions.
                continue
            choices = reference.get(glyph, set()) - seen
            if choices:
                code = min(choices, key=lambda candidate: (max(shared(candidate, other) for other in seen),
                                                            len(candidate), candidate))
                if len(code) >= 3:
                    result.append((glyph, code))
            if len(result) >= MAX_EXTENSION:
                break
    if len(result) > MAX_EXTENSION:
        raise ValueError("Additional stroke mappings exceeded the fixed budget")
    return result
