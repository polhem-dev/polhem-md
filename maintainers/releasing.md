# Releasing

Pushing a `v*` tag publishes the app: `.github/workflows/release.yml` packages it and creates the GitHub release. It
runs no tests.

## Before the tag

The macOS jobs of `.github/workflows/build-ci.yml` run on Intel machines, because GitHub is short of arm64 ones
([actions/runner-images#15291](https://github.com/actions/runner-images/issues/15291)). Run the tests on Apple silicon
before pushing the tag, on the commit to be tagged:

```bash
gh workflow run release-check.yml --ref main
```

- Push the tag only when the run passed and its commit is the one to be tagged. Nothing on GitHub stops a tag whose
  commit was not checked.
- A run cancelled after 15 minutes with "The job was not acquired by Runner" found no machine and tested nothing. Start
  it again with `gh run rerun <run-id> --failed`.

When GitHub has enough arm64 machines again, or withdraws the Intel ones, move the macOS jobs of `build-ci.yml` back to
`macos-latest`, and this check is no longer needed.
