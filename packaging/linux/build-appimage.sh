#!/usr/bin/env bash
# Package the self-contained linux-x64 publish directory as a type 2 AppImage.
set -euo pipefail
publish=$(realpath "${1:?Usage: build-appimage.sh PUBLISH_DIR VERSION OUTPUT_DIR}")
version=${2:?Missing application version}
output=${3:?Missing output directory}
project=$(cd "$(dirname "$0")/../.." && pwd)
binary="Simple-File-Renamer-$version"
test -x "$publish/$binary"
mkdir -p "$output"
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
app="$work/AppDir"
mkdir -p "$app/usr/lib" "$app/usr/bin"
cp -a "$publish" "$app/usr/lib/simple-file-renamer"
ln -s "../lib/simple-file-renamer/$binary" "$app/usr/bin/simple-file-renamer"
cat > "$app/AppRun" <<'LAUNCHER'
#!/bin/sh
root=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)
exec "$root/usr/bin/simple-file-renamer" "$@"
LAUNCHER
chmod 755 "$app/AppRun"
install -m 644 "$project/src/Assets/App.png" "$app/simple-file-renamer.png"
ln -s simple-file-renamer.png "$app/.DirIcon"
cat > "$app/simple-file-renamer.desktop" <<'DESKTOP'
[Desktop Entry]
Type=Application
Name=Simple File Renamer
Exec=simple-file-renamer %F
Icon=simple-file-renamer
Categories=Utility;FileTools;
Terminal=false
DESKTOP

curl -fsSL --retry 3 https://github.com/AppImage/type2-runtime/releases/download/20251108/runtime-x86_64 -o "$work/runtime"
(cd "$work" && sha256sum --check <<< '2fca8b443c92510f1483a883f60061ad09b46b978b2631c807cd873a47ec260d  runtime')
mksquashfs "$app" "$work/filesystem" -noappend -comp gzip -all-root -processors 2 -no-progress
cat "$work/runtime" "$work/filesystem" > "$work/package"
install -m 755 "$work/package" "$output/$binary-x86_64.AppImage"
