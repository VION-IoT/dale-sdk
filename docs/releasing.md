# Releasing

Maintainer reference. Not for public consumption — see the root [README](../README.md) for the user-facing intro.

## How versions work

Git tags drive versions. There is no `<Version>` in any SDK `.csproj`.

| Trigger | Published version | Destination |
|---|---|---|
| Push to `main` that builds (`publish.yml`'s "Scope the run" step decides) | `0.0.0-ci.{run_number}` | Private Azure DevOps feed only — for internal integration testing, never depend on from shipped code |
| Push tag `v0.2.0` | `0.2.0` | Private feed + nuget.org |
| Push tag `v0.2.0-preview.1` | `0.2.0-preview.1` | Private feed + nuget.org (treated as pre-release) |

All packages in this repository ship at the same version, bumped together.

## Every release is additive within its major

A logic-block library declares the oldest `Vion.Dale.Sdk` it runs on (the `MinimumDaleSdkVersion`
MSBuild property, else the version it is built against), and the host runtime warns when it is
older. That minimum is a sufficient answer only while each release is binary-compatible with the one
before it within a major — so that is gated, and additive from release to release is additive across
the major by induction.

- **The gate** is `publish.yml`'s `package-validation` job, on every pull request and push to `main`
  that builds: [`scripts/validate-packages.ps1`](../scripts/validate-packages.ps1) packs the solution
  with the .NET SDK's package validation against the previous release. At the desk,
  `pwsh scripts/validate-packages.ps1` does the same.
- **The baseline is derived, never bumped**: the highest `vMAJOR.MINOR.PATCH` tag reachable from the
  commit under test that does not point at it. After a release, the next pull request compares against
  it with no edit anywhere. A prerelease tag is not a baseline. The gate restores the baseline packages,
  so from the moment a release is tagged until its packages are on the feed every pull request's run
  fails restore with `NU1102`; a release whose publish failed blocks them until it is republished.
- **A package's first release is not validated.** The script names each project whose `.csproj` is
  absent from the baseline tag's tree, and those skip validation. It is keyed on the project file's
  path, not on the published package: a project moved to another path skips validation for one
  release, and a project that existed at the baseline tag unpacked and is now made packable fails
  restore (`NU1102`), because the script does not name it.
- **There is no suppression file.** A finding (`CP0001` a type removed or made internal, `CP0002` a
  member removed, `CP0006` a member added to an interface without a default implementation, …) is fixed
  in the code: add instead of change, give a new interface member a default implementation. A change
  that cannot be made additive waits for the next major.
- **What it does not cover**: behaviour, attribute semantics read by reflection, inlined constants and
  the introspection JSON — those are the spec corpus's and the golden tests'.
- **At 1.0** the previous release is of another major, and the script does not yet know to skip it:
  the pull request that starts 1.0 teaches it to, as part of the planned break.

## Cutting a release

Prerequisites:
- `main` is green on the commit you want to release.
- `gh` is installed and authenticated (`gh auth status`).

```bash
# Stable:
gh release create v0.2.0 --target main --generate-notes \
  --title "v0.2.0" --notes "Short release summary."

# Pre-release (add --prerelease for the UI badge; NuGet detects pre-release
# automatically from the SemVer suffix):
gh release create v0.2.0-preview.1 --target main --prerelease --generate-notes \
  --title "v0.2.0-preview.1" --notes "What this preview validates."
```

`gh release create` creates the git tag (at the `--target` commit) and the GitHub Release in one step. The new tag triggers [`publish.yml`](../.github/workflows/publish.yml):

1. Builds and packs every packable project with `Version` taken from the tag (strips the `v` prefix).
2. Runs the release smoke, [`scripts/release-smoke.ps1`](../scripts/release-smoke.ps1), over the packed
   set: the packed `dale` scaffolds, builds, tests and packs a new project, and `libraries/Vion.Diagnostics`
   builds and passes its tests, all against the packed packages alone. The script's help says what it
   asserts. A failure fails the run before either push.
3. Pushes `.nupkg` + `.snupkg` to the private Azure DevOps feed.
4. Publishes to nuget.org using a long-lived API key (`NUGET_API_KEY`).

Verify the result under the [VION-IoT profile on nuget.org](https://www.nuget.org/profiles/VION-IoT).

### When the release smoke fails

The run's log names the failing step, and the tool output above that line names the cause. First
confirm nothing was pushed: inside the `publish` job, its **Verify packages** step — the one that runs
the release smoke — failed, and both **Push** steps after it are skipped. The separate
`verify-packages` job runs only after both pushes, so a red there means the opposite (see below). With
nothing pushed the version is not burned — § Version immutability starts at publication:

- A cause outside the release — a feed or network failure while restoring — re-runs the failed job on
  the same tag, and nothing else.
- A fault in the release is fixed and the release cut again at the same number:

1. Fix the cause on a branch and merge it through a pull request, as any change.
2. Delete the GitHub release and its tag: `gh release delete vX.Y.Z --cleanup-tag --yes`.
3. Re-create both at the fixed `main` with the `gh release create` line above, which pushes the tag and
   runs `publish.yml` again.

Steps 2 and 3 move a tag other people may already have fetched, so a maintainer runs them by hand. If
anything *was* pushed — a failure in a later job, such as `verify-packages` — the version is burned
and the fix ships at the next number.

### Running the release smoke without a tag

Before tagging, or after changing anything a consumer's build meets (the `build/` targets, the
logic-block parser, the bundled template, the CLI), prove a packed set without releasing it. The
version must be release-shaped — `X.Y.Z` or `X.Y.Z-suffix`, for example `0.15.0-smoke.1`; the script
refuses a `0.0.0*` version, because the CLI scaffolds the previous release's references there.
Nothing is pushed either way.

- **From GitHub:** run the **Release smoke** workflow
  ([`release-smoke.yml`](../.github/workflows/release-smoke.yml)) with that version —
  `gh workflow run release-smoke.yml --ref <branch> -f version=0.15.0-smoke.1`.
- **At the desk:**

  ```bash
  dotnet build Vion.Dale.Sdk.sln -c Release -p:Version=0.15.0-smoke.1
  dotnet pack Vion.Dale.Sdk.sln -c Release --no-build -p:Version=0.15.0-smoke.1 -o ./artifacts
  pwsh -NoProfile -File scripts/release-smoke.ps1 -PackagesDir ./artifacts -Version 0.15.0-smoke.1
  ```

  The script works in a fresh directory under the system temp directory, with its own global
  packages folder, tool install and `dotnet new` template store, so it leaves the machine's `dale`,
  NuGet cache and templates as they were.

### After a release: update example/template references

**Every release obliges this bump — it is part of releasing, not a follow-up.** The templates,
examples and `libraries/` in this repo reference the SDK as NuGet packages, and their checked-in
versions must match a published `Vion.Dale.*` release (preview or stable). Skipping it leaves the next
commit shipping references to a version that is no longer current, and — because `dale upload` reads
each example's `<Version>` and the workflow passes `--skip-duplicate` — leaves the upload silently
doing nothing.

**Wait for the packages, not for the green run.** The publish job reporting success is not the
precondition — the packages landing on the feed is, and they land *one at a time*, minutes after the
run goes green (PR #134 saw ~5 min, with the last package ~40 s behind the rest; the 0.10.8 bump saw
~6 min). Bumping on the first green check fails restore for whichever package has not landed yet. The
check is one loop over the referenced ids:

```bash
for p in vion.dale.sdk vion.dale.sdk.http vion.dale.sdk.digitalio vion.dale.sdk.digitalio.testkit          vion.dale.sdk.analogio vion.dale.sdk.analogio.testkit vion.dale.sdk.temperatureio vion.dale.sdk.temperatureio.testkit vion.dale.sdk.modbus.core          vion.dale.sdk.modbus.tcp vion.dale.sdk.modbus.tcp.testkit vion.dale.sdk.modbus.rtu          vion.dale.sdk.modbus.rtu.testkit vion.dale.sdk.testkit vion.dale.sdk.http.testkit vion.dale.devhost vion.dale.devhost.web          vion.dale.sdk.mbus vion.dale.sdk.mbus.testkit; do
  curl -s "https://api.nuget.org/v3-flatcontainer/$p/index.json" | grep -q '"X.Y.Z"' || echo "missing: $p"
done
```

It is still a change like any other, so it goes on a branch and through a PR — never straight to `main`,
and never in the main checkout (`CLAUDE.md` § Parallel sessions):

1. `/vion-git:branch chore/package-refs-X-Y-Z` cuts the branch in the worktree
   `../dale-sdk-package-refs-X-Y-Z`, the version's dots written as dashes.
2. Open that worktree as the skill's report says — `cd` into it, or a session started there — since
   the next steps act on the directory they run in, and the commit and PR skills refuse the main
   checkout.
3. There, `pwsh scripts/set-version.ps1 -Version X.Y.Z -Scope references`.
4. `/vion-git:commit`, then `/vion-git:pr`.

`set-version.ps1` covers **templates, examples and `libraries/`** — the same three the paragraph above
obliges. Per project it updates the `Vion.Dale.*` `PackageReference`
versions, and for the one packable project per example and per library also its own `<Version>` (the
DevHost and Test projects do not pack). A library's `<Version>` is what triggers its upload, so it
tracks the SDK release here rather than being bumped separately — see
[`upload-libraries.yml`](../.github/workflows/upload-libraries.yml).

**Release notes for a library.** A library version that changes anything for its consumers gets its
notes as `release-notes/<Version>.md` in the library project's folder, next to its csproj. The notes
are free text, with no version line and no placeholder. A version that only tracks the SDK gets no
file. The file must reach `main` no later than the bump to that `<Version>`: either in the
reference PR or in an earlier PR that names the coming version. A file that lands after the bump
never reaches Cloud test, and it reaches production only if its own run's production upload is
approved before the bump's. Either way, write a late note with the dashboard's edit, in each
environment that lacks it.

**A package's first release is the one manual part.** The script rewrites references that exist and
only warns on one that does not, so a project whose tests wait for a package no release has carried yet
compiles them only under `-p:DaleLocalSource=true`, and nothing reddens while it waits. The bump after
that package's first release adds its `PackageReference` and deletes the exclusion by hand, as the
project's own comment says. Before merging any bump, grep the examples for `Compile Remove` and check
each exclusion's package against the feed.

Then check what the bump should *show*. A release that adds a capability is the moment to demonstrate
it in an example — several releases in this repo have carried an example change in the same breath
(`Guid` support, string formats, emission policy, service relations). Ask what the new version lets an
author do that the examples do not yet show.

(Note: the `Vion.Dale.Cli` package rewrites its bundled template's `PackageReference` versions at pack time to match its own `$(Version)` — see `Vion.Dale.Cli.csproj`. So a released tool's `dale new` output matches it regardless of when `set-version.ps1` last ran. The rewrite is **skipped for a `0.0.0*` version** — an untagged CI or local build is on no feed, so rewriting to it would produce a project that cannot restore; such a build's `dale new` scaffolds the checked-in references and says so.)

### After a release: answer the consumer

Where the release resolves a Jira item from the "Dale SDK Feedback" epic (VION-62), the item's
closing comment (written by `/fix`, naming the version) is the text the maintainer relays to the
consumer's channel — the consumer is holding a workaround until they know they can drop it and does
not read Jira.

## Version immutability

Once a version is published to nuget.org, the version ID is permanent. You can *unlist* a version (which hides it from search and `dotnet add package`), but the ID stays burned — you cannot re-upload the same version, even after yanking. Pick the next number for any subsequent change, even a tiny fix.

## Required configuration

One-time setup per repo. Flag this if you fork or rotate credentials:

- GitHub secret `AZURE_DEVOPS_PAT` — PAT with `Packaging: Read & write` on the Azure DevOps feed.
- GitHub secret `NUGET_API_KEY` — nuget.org API key scoped to push this SDK's packages. Rotate per nuget.org's policy (max 365 days).
- GitHub secret `DOCS_REPO_PAT` — PAT with `contents:write` on `VION-IoT/documentation`. Used by `publish.yml` to auto-push the API reference.
- GitHub secret `ARCHITECTURE_REPO_PAT` — used by `publish.yml` to open a drift issue on `VION-IoT/architecture` when the public-API manifest or the CLI help snapshot changes.
- GitHub secrets `DALE_CI_CLIENT_ID` / `DALE_CI_CLIENT_SECRET` — Keycloak service-account credentials, scoped per GitHub Environment (`test` and `production`), used by `examples.yml` and `upload-libraries.yml`. Every qualifying `main` push uploads to Cloud test automatically and parks a production upload behind a required-reviewer approval; see [`specs/cli.md`](specs/cli.md).

Trusted Publishing was the prior approach but does not currently work with reusable workflows: the OIDC `job_workflow_ref` claim points at the shared-workflows repo, not this repo, and nuget.org rejects the token exchange. See [community discussion #179952](https://github.com/orgs/community/discussions/179952). Re-evaluate when nuget.org adds reusable-workflow support.

## Documentation drift detection

`publish.yml` keeps [`docs/snapshots/publicapi-manifest.json`](snapshots/publicapi-manifest.json) and [`docs/snapshots/cli-help-snapshot.txt`](snapshots/cli-help-snapshot.txt) in sync with the code:

- On PRs, the snapshots are regenerated and auto-committed to the PR branch so `main` is always up-to-date.
- On `main` pushes, the snapshots are diffed against `HEAD~1` and any change opens an issue in [`VION-IoT/architecture`](https://github.com/VION-IoT/architecture) (both the public-API surface and the CLI help — `publish.yml` names that repository at both `gh issue create` sites) so the docs can be kept in step.
- On `main` pushes, a fresh `api-reference.md` is also pushed to the docs repo.

None of these run on tag pushes — tags are for publishing.
