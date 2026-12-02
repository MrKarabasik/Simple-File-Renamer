#!/usr/bin/env bash
# Run under a 1366x850 X11 display (xvfb-run in CI).
set -euo pipefail
app=$(realpath "${1:?Pass the packaged AppImage}")
sandbox=$(mktemp -d)
pid=
cleanup() {
  if [[ -n "$pid" ]]; then kill -- "-$pid" 2>/dev/null || true; fi
  rm -rf "$sandbox"
}
trap cleanup EXIT
export LANG=C.UTF-8 XDG_DATA_HOME="$sandbox/data" XDG_CONFIG_HOME="$sandbox/config" XDG_CACHE_HOME="$sandbox/cache"
export LIBGL_ALWAYS_SOFTWARE=1 APPIMAGE_EXTRACT_AND_RUN=1
mkdir -p "$sandbox/files/sub" "$XDG_DATA_HOME" "$XDG_CONFIG_HOME" "$XDG_CACHE_HOME"
convert -size 160x100 xc:'#15b349' "$sandbox/files/a.png"
echo keep > "$sandbox/files/b.txt"
echo nested > "$sandbox/files/sub/c.txt"
setsid "$app" "$sandbox/files" > "$sandbox/app.log" 2>&1 &
pid=$!
window=$(timeout 45 xdotool search --sync --onlyvisible --name '^Simple File Renamer$' | tail -1) || { cat "$sandbox/app.log"; exit 1; }
click() { xdotool mousemove --window "$window" "$1" "$2" click 1; }
wait_for_green() {
  local id=$1 x=$2 y=$3 color
  for i in {1..40}; do
    color=$(import -window "$id" -crop "1x1+$x+$y" -depth 8 txt:- | tail -1)
    if [[ "${color^^}" == *'#15B349'* ]]; then return 0; fi
    sleep .2
  done
  echo "Photo pixel missing at $x,$y ($color)" >&2; return 1
}
wait_for_green "$window" 450 203
xdotool mousemove --window "$window" 450 203 click --repeat 2 1
photo=$(timeout 10 xdotool search --sync --onlyvisible --name 'Preview.*a\.png' | tail -1)
wait_for_green "$photo" 400 285
xdotool windowfocus --sync "$photo" key Escape
sleep .3
xdotool windowfocus "$window"
# The first tile is the photo and the second is b.txt. Leave the text file unchecked.
click 615 152
click 125 378
xdotool type --clearmodifiers 'test-$&$&-'
click 90 460
click 185 503
xdotool key ctrl+a
xdotool type --clearmodifiers '12'
xdotool key Tab
click 1070 700
for i in {1..40}; do [[ -f "$sandbox/files/test-a-12.png" ]] && break; sleep .2; done
test -f "$sandbox/files/test-a-12.png"
test ! -e "$sandbox/files/a.png"
test "$(cat "$sandbox/files/b.txt")" = keep
test "$(cat "$sandbox/files/sub/c.txt")" = nested
echo 'AppImage rendered a thumbnail and a full preview, then renamed only the checked file.'
