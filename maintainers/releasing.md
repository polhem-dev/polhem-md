# Releasing

Pushing a `v*` tag publishes the app: `.github/workflows/release.yml` packages it and creates the GitHub release. It
runs no tests.

## Before the tag

Three checks cover what a pull request does not wait for. Run them on `main` when it is at the commit to be tagged, and
push the tag only when all three passed for that commit. Nothing on GitHub stops a tag whose commit was not checked.
`gh run list --commit <sha>` lists the runs of a commit.

### Tests on Apple silicon

The macOS jobs of `.github/workflows/build-ci.yml` run on Intel machines, because GitHub is short of arm64 ones
([actions/runner-images#15291](https://github.com/actions/runner-images/issues/15291)), so the tests are run on Apple
silicon by hand:

```bash
gh workflow run release-check.yml --ref main
```

A run cancelled after 15 minutes with "The job was not acquired by Runner" found no machine and tested nothing. Start
it again with `gh run rerun <run-id> --failed`.

When GitHub has enough arm64 machines again, or withdraws the Intel ones, move the macOS jobs of `build-ci.yml` back to
`macos-latest`, and this check is no longer needed.

### SonarCloud

`.github/workflows/sonarcloud.yml` analyzes `main` once a week, not each pull request, so new issues show up after the
merge. Analyze the commit to be tagged:

```bash
gh workflow run sonarcloud.yml --ref main
```

- The run waits for the quality gate and fails when the gate does. The issues are in the
  [SonarCloud project](https://sonarcloud.io/project/overview?id=polhem-dev_polhem-md); fix them before the tag.
  Releasing with a red gate is the maintainer's decision.
- A run with the warning "SONAR_TOKEN is not available" passed without analyzing anything.
- GitHub turns the weekly schedule off after 60 days without activity in the repository. A run by hand still works, and
  the workflow's page turns the schedule on again.

### iOS build

The `ios` job of `build-ci.yml` runs in a pull request only when a changed file can affect the iOS build, and it is not
a required check. Every push to `main` runs it, so the commit to be tagged has a Build CI run of its own: check that its
`ios` job passed. When that run is missing or was cancelled, start one by hand:

```bash
gh workflow run build-ci.yml --ref main
```
