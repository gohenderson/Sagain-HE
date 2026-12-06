#!/usr/bin/env bash
# Checks that the Saxon-HE zips java/ was extracted from are byte for byte the ones Saxonica
# published: downloads each from Saxonica's repository at the commit in
# tools/saxon-upstream.txt and compares its SHA-256 with java/SOURCE.txt. CI runs it on every
# pull request. Usage: tools/verify-upstream.sh
set -euo pipefail
repo="$(cd "$(dirname "$0")/.." && pwd)"
source_txt="$repo/java/SOURCE.txt"
version="$(sed -n 's/^Saxon-HE \([0-9.]*\),.*/\1/p' "$source_txt")"
major="${version%%.*}"
minor="${version#*.}"
commit="$(awk -v v="$version" '$1 == v { print $2 }' "$repo/tools/saxon-upstream.txt")"
[ -n "$commit" ] || { echo "No upstream commit for $version in tools/saxon-upstream.txt" >&2; exit 1; }

# The SHA-256 lines of SOURCE.txt, in order: the source zip, then the Java zip.
mapfile -t recorded < <(sed -n 's/^sha256: //p' "$source_txt")
paths=("$major/source/saxon${major}-${minor}source.zip" "$major/Java/SaxonHE${major}-${minor}J.zip")
status=0
for i in 0 1; do
  url="https://raw.githubusercontent.com/Saxonica/Saxon-HE/$commit/${paths[$i]}"
  actual="$(curl -fsSL --retry 3 "$url" | sha256sum | cut -d' ' -f1)"
  if [ "$actual" = "${recorded[$i]}" ]; then
    echo "ok        ${paths[$i]} at Saxonica/Saxon-HE@${commit:0:12}: $actual"
  else
    echo "MISMATCH  ${paths[$i]} at Saxonica/Saxon-HE@${commit:0:12}: $actual, SOURCE.txt has ${recorded[$i]}" >&2
    status=1
  fi
done
exit $status
