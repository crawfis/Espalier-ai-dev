#!/usr/bin/env bash
# The same as espalier.cmd, for Git Bash and for Claude Code's Bash tool:  ./espalier.sh help
here="$(cd "$(dirname "$0")" && pwd)"
[ -f "$here/run/out/espalier.dll" ] || dotnet build "$here/run" -c Release -o "$here/run/out" --nologo -v q || exit 1
exec dotnet "$here/run/out/espalier.dll" "$@"
