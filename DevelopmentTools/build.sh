#!/usr/bin/env bash

cd -- "$(dirname -- "${BASH_SOURCE[0]}")/../SourceCode" || exit 1

printf 'Updating database...\n'
bash ../DevelopmentTools/updateDatabase.sh "$@"
resultCode=$?

if [ "$resultCode" -eq 0 ]; then
	printf 'Rebuilding solution...\n'
	dotnet build --configuration Release -restore --target:Rebuild
	resultCode=$?
fi

if [[ ${1:-} == "release" ]] ; then

	if [ "$resultCode" -eq 0 ]; then
		printf 'Building Release JobsDb.CommandLine	...\n'
		dotnet publish --configuration Release --output JobsDb.CommandLine/Release/win-x64 -p:DebugType=embedded;IncludeNativeLibrariesForSelfExtract=true;PublishReadyToRun=true;PublishSingleFile=true --runtime win-x64 --self-contained JobsDb.CommandLine/JobsDb.CommandLine.csproj
		resultCode=$?
	fi

	if [ "$resultCode" -eq 0 ]; then
		mv -f -- 'JobsDb.CommandLine/Release/win-x64/jobsdb.exe' '../DevelopmentTools/jobsdb.exe'
		resultCode=$?
	fi
fi

if [ "$resultCode" -eq 0 ]; then
	printf 'Running all tests...\n'
	bash ../DevelopmentTools/test.sh
	resultCode=$?
fi

if [ "$resultCode" -ne 0 ]; then
	printf 'Build workflow failed with exit code %s.\n' "$resultCode" >&2
fi

exit "$resultCode"
