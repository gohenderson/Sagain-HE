#!/usr/bin/env python3
# New in the port: not a port of a Saxon file. It writes the Unicode normalization data that
# Sagain.JavaText.JavaNormalizer reads (src/Saxon/JavaText/Data/normalization.txt) from the
# Unicode Character Database, so the data's origin is the Unicode Consortium's own files.
#
# Copyright (c) the Sagain-HE contributors.
# This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
# of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
"""Writes src/Saxon/JavaText/Data/normalization.txt from the Unicode Character Database.

Usage: python3 tools/unicode/normalization-data.py UCD_DIR [OUTPUT]

UCD_DIR holds UnicodeData.txt and DerivedNormalizationProps.txt of one Unicode version
(tools/unicode/fetch-ucd.sh fetches 15.0.0, the version of Java 21, which the port's answers
are checked against). OUTPUT is src/Saxon/JavaText/Data/normalization.txt unless given.

Everything written is defined by the Unicode Standard (chapter 3 and UAX #15): combining
classes, full decompositions, the primary composites, and the characters with no normalization
boundary before them. Only the Python standard library is used, and not its unicodedata module,
whose Unicode version is the interpreter's.
"""

import os
import re
import sys

HANGUL_FIRST, HANGUL_LAST = 0xAC00, 0xD7A3


def read_fields(path):
    """The fields of each data line of a UCD file, comments and blank lines dropped."""
    with open(path, encoding="utf-8") as f:
        for line in f:
            line = line.split("#", 1)[0].strip()
            if line:
                yield [field.strip() for field in line.split(";")]


def version_of(path):
    """The Unicode version a derived UCD file names on its first line."""
    with open(path, encoding="utf-8") as f:
        m = re.search(r"-(\d+\.\d+\.\d+)\.txt", f.readline())
    if not m:
        raise SystemExit(f"{path}: no Unicode version on the first line")
    return m.group(1)


def load(ucd):
    combining = {}  # code point -> canonical combining class, where not 0
    canonical = {}  # code point -> its canonical decomposition mapping
    compatibility = {}  # code point -> its compatibility decomposition mapping
    range_start = None
    for f in read_fields(os.path.join(ucd, "UnicodeData.txt")):
        c = int(f[0], 16)
        # "<…, First>" and "<…, Last>" lines stand for a range with the same properties.
        if f[1].endswith(", First>"):
            range_start = c
            continue
        first = c
        if f[1].endswith(", Last>"):
            first, range_start = range_start, None
        cc = int(f[3])
        if cc:
            for x in range(first, c + 1):
                combining[x] = cc
        if f[5]:
            if first != c:
                raise SystemExit(f"UnicodeData.txt: a range with a decomposition at {f[0]}")
            if f[5].startswith("<"):
                compatibility[c] = [int(x, 16) for x in f[5].split(">", 1)[1].split()]
            else:
                canonical[c] = [int(x, 16) for x in f[5].split()]

    excluded = set()  # Full_Composition_Exclusion
    for f in read_fields(os.path.join(ucd, "DerivedNormalizationProps.txt")):
        if len(f) > 1 and f[1] == "Full_Composition_Exclusion":
            first, _, last = f[0].partition("..")
            excluded.update(range(int(first, 16), int(last or first, 16) + 1))
    return combining, canonical, compatibility, excluded


def main(args):
    if not 1 <= len(args) <= 2:
        raise SystemExit(__doc__)
    ucd = args[0]
    here = os.path.dirname(os.path.abspath(__file__))
    output = args[1] if len(args) > 1 else os.path.join(
        here, "..", "..", "src", "Saxon", "JavaText", "Data", "normalization.txt")
    version = version_of(os.path.join(ucd, "DerivedNormalizationProps.txt"))
    combining, canonical, compatibility, excluded = load(ucd)

    def ccc(c):
        return combining.get(c, 0)

    def reorder(cps):
        """The canonical ordering algorithm: a stable sort of each run of non-starters."""
        out, run = [], []
        for c in cps:
            if ccc(c):
                run.append(c)
            else:
                out.extend(sorted(run, key=ccc))
                run = []
                out.append(c)
        out.extend(sorted(run, key=ccc))
        return out

    def decompose(c, compat):
        """The full decomposition of one code point (Hangul syllables aren't asked for)."""
        mapping = canonical.get(c)
        if mapping is None and compat:
            mapping = compatibility.get(c)
        if mapping is None:
            return [c]
        return reorder([x for m in mapping for x in decompose(m, compat)])

    # A primary composite is a character with a canonical decomposition that isn't excluded
    # from composition; its mapping is always a pair.
    composites = {}
    for c, mapping in canonical.items():
        if c not in excluded:
            if len(mapping) != 2:
                raise SystemExit(f"{c:X}: a primary composite whose mapping isn't a pair")
            composites[tuple(mapping)] = c

    def hexes(cps):
        return "".join(f" {x:X}" for x in cps)

    def ranges(tag, values, extra=lambda first: ""):
        """Lines for the runs of consecutive code points that share a value."""
        lines, start, previous = [], None, None
        for c in sorted(values):
            if start is not None and (c != previous + 1 or values[c] != values[start]):
                lines.append(f"{tag} {start:X} {previous:X}{extra(start)}\n")
                start = None
            if start is None:
                start = c
            previous = c
        if start is not None:
            lines.append(f"{tag} {start:X} {previous:X}{extra(start)}\n")
        return lines

    out = [
        "# Generated by tools/unicode/normalization-data.py: do not edit.\n",
        f"# Unicode normalization data, derived from the Unicode Character Database {version}\n",
        "# (UnicodeData.txt and DerivedNormalizationProps.txt). Copyright (c) Unicode, Inc.; used\n",
        "# under the Unicode License (LICENSE-Unicode.txt in the folder above). Code points are\n",
        "# hexadecimal.\n",
        "# C <first> <last> <class>      canonical combining class (not 0)\n",
        "# D <c> <decomposition>         full canonical decomposition (Hangul syllables left out)\n",
        "# K <c> <decomposition>         full compatibility decomposition, where it isn't the canonical one\n",
        "# P <first> <second> <c>        primary composite: first + second compose to c\n",
        "# B <first> <last>              no normalization boundary before these in NFD\n",
        "# E <first> <last>              no normalization boundary before these in NFKD\n",
    ]
    out += ranges("C", combining, lambda first: f" {combining[first]}")

    compat_lines, pair_lines = [], []
    no_boundary = {False: {}, True: {}}
    for c in range(0x110000):
        if 0xD800 <= c <= 0xDFFF or HANGUL_FIRST <= c <= HANGUL_LAST:
            continue
        nfd = decompose(c, False)
        nfkd = decompose(c, True)
        if nfd != [c]:
            out.append(f"D {c:X}{hexes(nfd)}\n")
        if nfkd != nfd:
            compat_lines.append(f"K {c:X}{hexes(nfkd)}\n")
        # There's no boundary before a character whose decomposition starts with a non-starter:
        # it can reorder with, or compose with, what comes before.
        if ccc(nfd[0]):
            no_boundary[False][c] = True
        if ccc(nfkd[0]):
            no_boundary[True][c] = True
    out += compat_lines
    for c in sorted(composites.values()):
        first, second = canonical[c]
        pair_lines.append(f"P {first:X} {second:X} {c:X}\n")
    out += pair_lines
    out += ranges("B", no_boundary[False])
    out += ranges("E", no_boundary[True])

    with open(output, "w", encoding="ascii", newline="\n") as f:
        f.writelines(out)


if __name__ == "__main__":
    main(sys.argv[1:])
