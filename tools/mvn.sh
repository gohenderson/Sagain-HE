#!/usr/bin/env bash
# Runs Maven 3.9.11, whatever Maven is installed (or none), downloading it once into
# ~/.cache/sagain-maven. CI and tools/update-maven-checksums.sh use it: the plugins Maven
# runs by default (resources, surefire, jar and so on) depend on Maven's version, and
# .github/maven-checksums lists exactly the ones 3.9.11 uses (BUILDING.md, "Trusted checksums").
#
# Fetched from Google's mirror of Maven Central, falling back to Maven Central, and checked
# against the SHA-512 Apache publishes for it.
set -euo pipefail

version=3.9.11
sha512=bcfe4fe305c962ace56ac7b5fc7a08b87d5abd8b7e89027ab251069faebee516b0ded8961445d6d91ec1985dfe30f8153268843c89aa392733d1a3ec956c9978
home="${XDG_CACHE_HOME:-$HOME/.cache}/sagain-maven/apache-maven-$version"

if [ ! -x "$home/bin/mvn" ]; then
  path=org/apache/maven/apache-maven/$version/apache-maven-$version-bin.tar.gz
  parent="$(dirname "$home")"
  mkdir -p "$parent"
  archive="$(mktemp "$parent/download.XXXXXX")"
  trap 'rm -f "$archive"' EXIT
  fetched=
  for repo in https://maven-central.storage-download.googleapis.com/maven2 https://repo1.maven.org/maven2; do
    if curl -sSfL --retry 3 --retry-delay 10 -o "$archive" "$repo/$path"; then
      fetched=yes
      break
    fi
    echo "Couldn't fetch $repo/$path; trying the next repository." >&2
  done
  [ -n "$fetched" ] || { echo "Couldn't fetch Maven $version from any repository." >&2; exit 1; }
  echo "$sha512  $archive" | sha512sum -c --quiet
  rm -rf "$home"
  tar -xzf "$archive" -C "$parent"
fi

exec "$home/bin/mvn" "$@"
