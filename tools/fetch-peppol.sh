#!/usr/bin/env bash
# Fetches the Peppol and EN 16931 validation artefacts that PeppolValidationTests runs, at pinned
# versions, into a directory (by default .peppol/ at the top of the repository):
#
#   bis/      OpenPEPPOL's peppol-bis-invoice-3: the Peppol BIS Billing 3 Schematron and its
#             unit tests (EUPL 1.2)
#   en16931/  CEN's eInvoicing-EN16931: the EN 16931 UBL validation XSLT and its unit tests
#             (EUPL 1.2)
#   schxslt/  SchXslt 1.10.1, which compiles Schematron to XSLT (MIT), from Maven Central
#             (through Google's mirror of it)
#
# They aren't committed: they're other projects' files, under their own licences. Then run the
# tests with SAGAIN_PEPPOL_DIR set to the directory (TESTING.md).
set -euo pipefail

dir="${1:-$(cd "$(dirname "$0")/.." && pwd)/.peppol}"
mkdir -p "$dir"

fetch() { # repository, commit, directory
  local target="$dir/$3"
  if [ "$(git -C "$target" rev-parse HEAD 2>/dev/null || true)" = "$2" ]; then
    return
  fi
  rm -rf "$target"
  git init -q "$target"
  git -C "$target" fetch -q --depth 1 "https://github.com/$1.git" "$2"
  git -C "$target" -c advice.detachedHead=false checkout -q FETCH_HEAD
}

fetch OpenPEPPOL/peppol-bis-invoice-3 35f81dfd97a01043af84e4c546686fd6ff824877 bis
fetch ConnectingEurope/eInvoicing-EN16931 b17b2695e5e3e021945c38658326b78a76f80f84 en16931

jar="$dir/schxslt-1.10.1.jar"
if [ ! -f "$jar" ]; then
  # Google's mirror of Maven Central first (the one .github/maven-settings.xml names): Maven
  # Central itself sometimes answers CI runners with 429 (too many requests). Maven Central is
  # the fallback, and the checksum is the same whichever answers.
  path=name/dmaus/schxslt/schxslt/1.10.1/schxslt-1.10.1.jar
  fetched=
  for repo in https://maven-central.storage-download.googleapis.com/maven2 https://repo1.maven.org/maven2; do
    if curl -sSfL --retry 3 --retry-delay 10 -o "$jar.part" "$repo/$path"; then
      fetched=yes
      break
    fi
    echo "Couldn't fetch $repo/$path; trying the next repository." >&2
  done
  [ -n "$fetched" ] || { echo "Couldn't fetch SchXslt from any repository." >&2; exit 1; }
  echo "4f4f21edab7b37f96ad59ae12a344d3510f1092ac46b6d81a4efa0120b73cb58  $jar.part" | sha256sum -c --quiet
  mv "$jar.part" "$jar"
fi
rm -rf "$dir/schxslt"
mkdir -p "$dir/schxslt"
(cd "$dir/schxslt" && unzip -q "$jar" 'xslt/*')

echo "$dir"
