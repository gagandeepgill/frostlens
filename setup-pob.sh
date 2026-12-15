#!/usr/bin/env bash
set -eu
cd "$(dirname "$0")"
mkdir -p bin
cd bin
fetch_release(){
    local folder=$1 url=$2 digest=$3
    if [[ -e "$folder" ]]; then
        echo "$folder already exists. Keep the existing local copy."
        return
    fi
    local stage
    stage=$(mktemp -d ./install.XXXXXXXX)
    curl --fail --location --retry 2 "$url" -o "$stage/input.zip"
    echo "$digest  $stage/input.zip" | sha256sum -c -
    unzip -q "$stage/input.zip" -d "$stage"
    mv -T "$stage/$folder" "$folder"
    rm "$stage/input.zip"
    rmdir "$stage"
}
rev=26968f47dadf71fa1e5055be8459dc069c9a4d22
fetch_release "ExileLens-$rev" "https://codeload.github.com/arewoz/ExileLens/zip/$rev" fac8e6e61338416a25d6938394b33f229543cf74bceb35f2a7e93c9350a8f3c9
fetch_release PathOfBuilding-PoE2-0.26.0 https://codeload.github.com/PathOfBuildingCommunity/PathOfBuilding-PoE2/zip/refs/tags/v0.26.0 6cd59e91c2f1c4d53728c87c22c810f9fbd3389eabdf1c479f299ca4ae395cc7
