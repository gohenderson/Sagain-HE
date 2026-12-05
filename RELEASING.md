# Releasing

Releases are made by hand, by the repository owner:

1. Actions → **Release** → Run workflow, with a SemVer version: `13.1.0-alpha.1` while the port
   is incomplete (the first two numbers follow the Saxon-HE release it's ported from).
2. It runs the whole Build, then waits for your approval in the **release** environment.
3. Approved, it packs `SaxonHE.Net`, tags the commit `v13.1.0-alpha.1`, and creates a GitHub
   release with the `.nupkg` and `.snupkg` (a pre-release when the version has a suffix).
4. With a `NUGET_API_KEY` secret on the release environment, it also pushes to nuget.org.
