#!/usr/bin/env bash
# Records the SHA-256 of every artifact the Java reference build downloads (plugins, their
# dependencies and Saxon's dependencies) into .github/maven-checksums/checksums.sha256, then
# checks each one against the file Maven Central itself serves. CI's Maven fetches through
# Google's mirror (.github/maven-settings.xml) and fails on any artifact whose SHA-256 isn't in
# that file (BUILDING.md, "Trusted checksums"), so a mirror can't substitute a different file.
#
# Run it after changing java/pom.xml (a new Saxon version) and commit the file. It downloads
# into a fresh local repository, so nothing already in ~/.m2 is trusted without being checked.
#
#   tools/update-maven-checksums.sh            record, then check against Maven Central
#   tools/update-maven-checksums.sh --check    only check the committed file against Maven Central
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
dir="$root/.github/maven-checksums"
file="$dir/checksums.sha256"
central=https://repo1.maven.org/maven2

if [ "${1:-}" != --check ]; then
  repo="$(mktemp -d)"
  trap 'rm -rf "$repo"' EXIT
  rm -f "$file"
  mkdir -p "$dir"
  flags=(
    -B -ntp -q -s "$root/.github/maven-settings.xml" -f "$root/java/pom.xml"
    "-Dmaven.repo.local=$repo"
    -Daether.artifactResolver.postProcessor.trustedChecksums=true
    -Daether.artifactResolver.postProcessor.trustedChecksums.checksumAlgorithms=SHA-256
    -Daether.artifactResolver.postProcessor.trustedChecksums.record=true
    -Daether.trustedChecksumsSource.summaryFile=true
    -Daether.trustedChecksumsSource.summaryFile.originAware=false
    "-Daether.trustedChecksumsSource.summaryFile.basedir=$dir"
  )
  # The same goals as CI (build.yml's Java job), so the same artifacts.
  "$root/tools/mvn.sh" "${flags[@]}" package
  "$root/tools/mvn.sh" "${flags[@]}" dependency:build-classpath "-Dmdep.outputFile=$repo/cp.txt"
  rm -f "$file.bak"
  LC_ALL=C sort -k2 -o "$file" "$file"
fi

# Each file's bytes from Maven Central, not its .sha1 or the mirror's: slowly, as Central
# answers bursts with 429.
tmp="$(mktemp)"
bad=0
n=0
while read -r sum path; do
  curl -sSfL --retry 5 --retry-delay 10 --retry-all-errors -o "$tmp" "$central/$path"
  if [ "$(sha256sum "$tmp" | cut -d' ' -f1)" != "$sum" ]; then
    echo "Differs from Maven Central: $path" >&2
    bad=1
  fi
  n=$((n + 1))
done < "$file"
rm -f "$tmp"
[ "$bad" = 0 ] || exit 1
echo "$n artifacts match Maven Central."
