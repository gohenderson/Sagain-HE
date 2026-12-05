#!/usr/bin/env bash
# Extracts Saxon-HE's Java source for one release from the upstream zips in this repository
# into java/, the reference the C# port follows. Usage: tools/extract-source.sh 13.1
#
# The zips come from Saxonica's Saxon-HE repository (this repository is its fork; "Sync fork"
# brings new ones). The source zip holds the preprocessed Java source of SaxonJ-HE; the Java
# zip holds the release's own libraries. java/SOURCE.txt records which zips and their SHA-256,
# so anyone can check that java/ is exactly what Saxonica published.
set -euo pipefail

version="${1:?usage: tools/extract-source.sh MAJOR.MINOR (e.g. 13.1)}"
major="${version%%.*}"
minor="${version#*.}"
repo="$(cd "$(dirname "$0")/.." && pwd)"
src_zip="$repo/$major/source/saxon${major}-${minor}source.zip"
java_zip="$repo/$major/Java/SaxonHE${major}-${minor}J.zip"
[ -f "$src_zip" ] || { echo "No $src_zip" >&2; exit 1; }
[ -f "$java_zip" ] || { echo "No $java_zip" >&2; exit 1; }

out="$repo/java"
# Java files to src/main/java, everything else (net/sf/saxon/data/…) to src/main/resources,
# at the same paths, so the classpath sees them as SaxonJ does.
rm -rf "$out/src"
mkdir -p "$out/src/main/java" "$out/src/main/resources"
unzip -q "$src_zip" '*.java' -d "$out/src/main/java"
unzip -q "$src_zip" -x '*.java' -d "$out/src/main/resources"
find "$out/src/main/resources" -type d -empty -delete

# The release's notices (licences of Saxon and the libraries it ships).
rm -rf "$out/notices"
unzip -q -j "$java_zip" 'notices/*' -d "$out/notices"

java_files=$(find "$out/src/main/java" -name '*.java' | wc -l | tr -d ' ')
other_files=$(find "$out/src/main/resources" -type f | wc -l | tr -d ' ')
{
  echo "Saxon-HE $version, extracted by tools/extract-source.sh"
  echo
  echo "source: ${src_zip#$repo/}"
  echo "sha256: $(sha256sum "$src_zip" | cut -d' ' -f1)"
  echo "java:   ${java_zip#$repo/}"
  echo "sha256: $(sha256sum "$java_zip" | cut -d' ' -f1)"
  echo
  echo "files:  $java_files Java, $other_files other"
} > "$out/SOURCE.txt"
cat "$out/SOURCE.txt"
