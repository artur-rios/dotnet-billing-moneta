#!/usr/bin/env bash
# The `coverage` check: the tests with coverage collected, and the HTML coverage report in coverage-report/, which
# the check archives (`coverage-report/**`) and the library's docs site is built with (`deploy.inputs:
# [coverage]`, the docs Dockerfile). It ports the coverage steps of the library's build-docs-and-coverage-report.yml.
# yggdrasil.yml runs it in the pinned .NET SDK image from the repository's root.
#
# This is CI's only check and its one run of the test suite: it runs ci/test.sh first, which formats, builds and
# checks the categories but runs no test, then every test once, on that build. Every
# test runs, of both categories, and each is logged as it finishes. A test that fails fails the check, and so does
# one that skips: a skipped test would pass the check without running and under-report coverage.
#
# REPORTGENERATOR_LICENSE, when set and not empty, is ReportGenerator's PRO license (yggdrasil.yml binds the Jenkins
# credential reportgenerator-license to it). Without it -- a build of a renovate/* branch binds no credential, nor
# does a run on your machine -- the free report is made instead, and the output says so. The license is passed to
# ReportGenerator as an argument. At its default verbosity ReportGenerator prints its arguments, and the first 6
# characters of the license with them, which Jenkins' masking (it masks only the whole string) would not hide:
# `-verbosity:Warning` keeps that block out of the log.
set -euo pipefail

SOLUTION='src/ArturRios.Billing.Moneta.sln'
# renovate: datasource=nuget depName=dotnet-reportgenerator-globaltool
REPORTGENERATOR_VERSION=5.6.0

case $SOLUTION in
  *'<'*) echo "ci/coverage.sh: set SOLUTION at the top of the script to the library's solution (it still has the placeholder $SOLUTION)" >&2; exit 2 ;;
esac

# The repository's root, wherever this is run from.
cd "$(dirname "${BASH_SOURCE[0]}")/.."

export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1

# First ci/test.sh: restore, `dotnet format --verify-no-changes`, the Release build, and a test without a Category trait
# fails. The tests below run on that build (--no-build).
ci/test.sh

# Raw results go to coverage/ and the report to coverage-report/: neither is committed.
# The solution has one test project per package. Each runs on its own, into a results file named after it: run
# together, they would write one file in turn and the skip check below would read only the last project's.
rm -rf coverage coverage-report
solution_dir=$(dirname "$SOLUTION")
test_projects=()
while IFS= read -r project; do
  if grep -q 'Microsoft\.NET\.Test\.Sdk' "$project"; then test_projects+=("$project"); fi
done < <(grep -oE '"[^"]+\.csproj"' "$SOLUTION" | tr -d '"' | sed "s|[\]|/|g; s|^|$solution_dir/|")
if [ "${#test_projects[@]}" -eq 0 ]; then
  echo "ci/coverage.sh: $SOLUTION has no test project (one referencing Microsoft.NET.Test.Sdk)" >&2
  exit 1
fi
for project in "${test_projects[@]}"; do
  dotnet test "$project" --configuration Release --no-build --collect:"XPlat Code Coverage" \
    --logger "console;verbosity=normal" \
    --logger "trx;LogFileName=$(basename "$project" .csproj).trx" --results-directory coverage
done
if grep -q 'outcome="NotExecuted"' coverage/*.trx; then
  echo "ci/coverage.sh: a test was skipped (the log above names it as Skipped), and every test must run" >&2
  exit 1
fi

# The tool is installed into a directory of its own, not the user's global tools: the check runs as whoever the
# CI engine runs it as, with no promise about a writable home.
tools=$(mktemp -d)
trap 'rm -rf "$tools"' EXIT
dotnet tool install dotnet-reportgenerator-globaltool --version "$REPORTGENERATOR_VERSION" --tool-path "$tools"

arguments=("-reports:coverage/**/coverage.cobertura.xml" "-targetdir:coverage-report" "-reporttypes:Html" "-verbosity:Warning")
if [ -n "${REPORTGENERATOR_LICENSE:-}" ]; then
  arguments+=("-license:$REPORTGENERATOR_LICENSE")
else
  echo "ci/coverage.sh: REPORTGENERATOR_LICENSE is not set (a renovate/* build, or no credential): making the free report"
fi
"$tools/reportgenerator" "${arguments[@]}"
