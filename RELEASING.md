# Releasing

Releases are made by hand, by the repository owner:

1. Before each release, move the lines of `src/Saxon/PublicAPI.Unshipped.txt`
   (all but `#nullable enable`) into `src/Saxon/PublicAPI.Shipped.txt`, in a pull request, so
   that the API the release ships is the one later changes are checked against. A
   `*REMOVED*` line takes its line out of `PublicAPI.Shipped.txt` instead of adding one.
2. Actions → **Release** → Run workflow, with a SemVer version: `13.1.0-alpha.1` while the port
   is incomplete (the first two numbers follow the Saxon-HE release it's ported from).
3. It runs the whole Build, then waits for your approval in the **release** environment.
4. Approved, it packs `Sagain-HE`, tags the commit `v13.1.0-alpha.1`, and creates a GitHub
   release with the `.nupkg` and `.snupkg` (a pre-release when the version has a suffix).
5. With a `NUGET_USER` variable set, it also pushes to nuget.org by
   [trusted publishing](https://learn.microsoft.com/nuget/nuget-org/trusted-publishing): the job's
   GitHub OIDC token is swapped (`NuGet/login`) for a short-lived API key, so no key is stored.

Run again for a version that is already released on GitHub, the workflow packs nothing and
creates no release: it downloads that release's `.nupkg` and `.snupkg` and pushes them, so
nuget.org gets the same bytes as the GitHub release.

## nuget.org trusted publishing (once)

1. On nuget.org, under your account → **Trusted Publishing**, add a GitHub Actions policy:
   repository owner `gohenderson`, repository `Sagain-HE`, workflow file `release.yml`,
   environment `release`.
2. In the repository, Settings → Environments → **release** → Environment variables, add
   `NUGET_USER` with your nuget.org user name (the profile name, not the email address).
   A repository variable works too.
