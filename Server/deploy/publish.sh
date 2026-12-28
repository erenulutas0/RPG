#!/usr/bin/env bash
# Server/deploy/publish.sh [out-folder] - the build the machine runs, made on any computer with the .NET SDK
# (Server/deploy/README.md). Framework-dependent and portable: the machine runs it with its ASP.NET Core runtime
# ("dotnet Cryptforge.Server.Host.dll"); SQLite's native library for linux-x64 comes in runtimes/linux-x64/native.
# The tarball is named after the commit, so a release folder on the machine says what it is.
set -euo pipefail

root=$(cd "$(dirname "$0")/../.." && pwd)
out=${1:-$root/out}
commit=$(git -C "$root" rev-parse --short=8 HEAD)
if [ -n "$(git -C "$root" status --porcelain -- Server/src)" ]; then
  echo "Server/src has changes not committed: a release is built from a commit." >&2
  exit 1
fi

stage="$out/arena-$commit"
rm -rf "$stage"
dotnet publish "$root/Server/src/Host" -c Release -o "$stage" -p:NuGetAudit=false
test -f "$stage/runtimes/linux-x64/native/libe_sqlite3.so" || { echo "SQLite's linux-x64 library is missing" >&2; exit 1; }
cp "$root/Server/deploy/"*.sh "$stage/"
# What the machine itself needs, beside the scripts: arena-back.sh sets it up from here.
mkdir -p "$stage/machine"
cp "$root/Server/deploy/"{arena.env,Caddyfile,journald-cryptforge.conf,cryptforge-*} "$stage/machine/"
echo "$commit" > "$stage/COMMIT"
tar -C "$out" -czf "$out/arena-$commit.tar.gz" "arena-$commit"
echo "$out/arena-$commit.tar.gz"
