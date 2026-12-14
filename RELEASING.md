# Releasing

Releases are made by hand, by the repository owner:

1. Before each release, move the lines of `src/Saxon/PublicAPI.Unshipped.txt`
   (all but `#nullable enable`) into `src/Saxon/PublicAPI.Shipped.txt`, in a pull request, so
   that the API the release ships is the one later changes are checked against.
2. Actions → **Release** → Run workflow, with a SemVer version: `13.1.0-alpha.1` while the port
   is incomplete (the first two numbers follow the Saxon-HE release it's ported from).
3. It runs the whole Build, then waits for your approval in the **release** environment.
4. Approved, it packs `Sagain-HE`, tags the commit `v13.1.0-alpha.1`, and creates a GitHub
   release with the `.nupkg` and `.snupkg` (a pre-release when the version has a suffix).
5. With a `NUGET_API_KEY` secret on the release environment, it also pushes to nuget.org.
