#!/bin/sh
# Build once, then run the independent test groups at the same time.
cd "$(dirname "$0")/.." || exit 1
dotnet build tests/Tests.csproj -v q --nologo 2>&1 | grep -E "error|Warn|Elapsed" ; t=$(mktemp -d); rc=0
run(){ dotnet test tests/Tests.csproj --no-build --nologo --filter "$2" >"$t/$1" 2>&1; echo $? >"$t/$1.rc"; }
run image "FullyQualifiedName~Reads_every|FullyQualifiedName~Blank_screen" &
run scroll "FullyQualifiedName~when_scrolled" &
run logic "FullyQualifiedName!~Reads_every&FullyQualifiedName!~Blank_screen&FullyQualifiedName!~when_scrolled" &
wait
for g in image scroll logic; do echo "== $g"; if [ "$(cat "$t/$g.rc")" = 0 ]; then tail -1 "$t/$g"; else rc=1; grep -v "^$" "$t/$g" | head -40; fi; done
exit $rc
