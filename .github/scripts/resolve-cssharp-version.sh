#!/usr/bin/env bash
# Prints the CounterStrikeSharp version to build against: the given version, or else the newest one that is both on
# NuGet (CounterStrikeSharp.API, needed to compile) and released on GitHub with the Linux and Windows runtime zips
# (needed for the with-cssharp packages). A GitHub release can come out before its NuGet package, or the other way
# round, so the newest NuGet version is not always usable yet.
set -euo pipefail

if [ -n "${1:-}" ]; then
    echo "${1#v}"
    exit 0
fi

auth=()
if [ -n "${GITHUB_TOKEN:-}" ]; then
    auth=(-H "Authorization: Bearer $GITHUB_TOKEN")
fi

versions=$(curl -fsSL https://api.nuget.org/v3-flatcontainer/counterstrikesharp.api/index.json |
    jq -r '.versions[] | select(test("^[0-9]+(\\.[0-9]+)*$"))' | tr -d '\r' | sort -V -r | head -n 5)

for v in $versions; do
    assets=$(curl -fsSL "${auth[@]}" "https://api.github.com/repos/roflmuffin/CounterStrikeSharp/releases/tags/v$v" 2>/dev/null |
        jq -r '.assets[].name' 2>/dev/null | tr -d '\r' || true)
    if grep -q "^counterstrikesharp-with-runtime-linux-$v" <<<"$assets" &&
       grep -q "^counterstrikesharp-with-runtime-windows-$v" <<<"$assets"; then
        echo "$v"
        exit 0
    fi
    echo "CounterStrikeSharp $v is on NuGet but has no GitHub release with the runtime zips yet, trying an older one" >&2
done

echo "No CounterStrikeSharp version found on both NuGet and GitHub" >&2
exit 1
