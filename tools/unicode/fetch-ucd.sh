#!/usr/bin/env bash
# Fetches the two files of the Unicode Character Database that
# tools/unicode/normalization-data.py reads, at the Unicode version of Java 21 (15.0.0), into a
# directory (by default .ucd/ at the top of the repository), and prints the directory.
#
# They aren't committed: they're the Unicode Consortium's files, under the Unicode License
# (src/Saxon/JavaText/LICENSE-Unicode.txt). What is committed is the data derived from them,
# src/Saxon/JavaText/Data/normalization.txt, and CI checks that it is exactly what the script
# writes from these files, so a file that isn't the Consortium's fails that check.
set -euo pipefail

version=15.0.0
dir="${1:-$(cd "$(dirname "$0")/../.." && pwd)/.ucd}"
mkdir -p "$dir"
for name in UnicodeData.txt DerivedNormalizationProps.txt; do
  if [ ! -f "$dir/$name" ]; then
    curl -sSfL --retry 3 --retry-delay 10 -o "$dir/$name.part" "https://www.unicode.org/Public/$version/ucd/$name"
    mv "$dir/$name.part" "$dir/$name"
  fi
done
echo "$dir"
