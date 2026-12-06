#!/usr/bin/env bash
# Extracts Saxon-HE's Java source for one release into java/, the reference the C# port
# follows. Usage: tools/extract-source.sh 13.1
#
# The zips are Saxonica's, as published in their Saxon-HE repository
# (https://github.com/Saxonica/Saxon-HE). They are not kept in git: each version is a release
# of this repository, tagged saxon-he-MAJOR.MINOR-archive, and this script downloads its zips into
# .saxon/ (git-ignored) the first time. The source zip holds the preprocessed Java source of
# SaxonJ-HE; the Java zip holds the release's own libraries. java/SOURCE.txt records which zips
# and their SHA-256, so anyone can check that java/ is exactly what Saxonica published.
set -euo pipefail

version="${1:?usage: tools/extract-source.sh MAJOR.MINOR (e.g. 13.1)}"
major="${version%%.*}"
minor="${version#*.}"
repo="$(cd "$(dirname "$0")/.." && pwd)"
release="https://github.com/gohenderson/XsltSharp/releases/download/saxon-he-$version-archive"
cache="$repo/.saxon/$version"
src_name="saxon${major}-${minor}source.zip"
java_name="SaxonHE${major}-${minor}J.zip"
mkdir -p "$cache"
for name in "$src_name" "$java_name"; do
  if [ ! -f "$cache/$name" ]; then
    echo "Downloading $name from the saxon-he-$version-archive release" >&2
    curl -fsSL --retry 3 -o "$cache/$name.part" "$release/$name" \
      || { rm -f "$cache/$name.part"; echo "No $name in $release" >&2; exit 1; }
    mv "$cache/$name.part" "$cache/$name"
  fi
done
src_zip="$cache/$src_name"
java_zip="$cache/$java_name"
upstream="$(awk -v v="$version" '$1 == v { print $2 }' "$repo/tools/saxon-upstream.txt")"
[ -n "$upstream" ] || { echo "No upstream commit for $version in tools/saxon-upstream.txt" >&2; exit 1; }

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
  echo "source: $src_name (release saxon-he-$version-archive)"
  echo "sha256: $(sha256sum "$src_zip" | cut -d' ' -f1)"
  echo "java:   $java_name (release saxon-he-$version-archive)"
  echo "sha256: $(sha256sum "$java_zip" | cut -d' ' -f1)"
  echo
  echo "upstream: https://github.com/Saxonica/Saxon-HE/tree/$upstream/$major"
  echo "  (Saxonica's commit that published both zips; tools/verify-upstream.sh compares them)"
  echo
  echo "files:  $java_files Java, $other_files other"
} > "$out/SOURCE.txt"
cat "$out/SOURCE.txt"
