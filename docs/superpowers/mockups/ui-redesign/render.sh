#!/usr/bin/env bash
# Draws the mockups: render.sh  (needs Chrome; own throwaway profile)
cd "$(dirname "$0")"; P=$(mktemp -d)
shot(){ timeout 60 "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome" --headless=new --user-data-dir="$P" --allow-file-access-from-files --hide-scrollbars --window-size=1920,1080 --virtual-time-budget=3000 --screenshot="$PWD/$2" "file://$(python3 -c 'import urllib.parse,sys;print(urllib.parse.quote(sys.argv[1]))' "$PWD/src")/$1" >/dev/null 2>&1; }
shot "hud.html" 1-calm.png; shot "hud.html#board" 2-board.png; shot "hud.html#hover" 3-hover.png
[ -f src/menu.html ] && shot "menu.html" 4-menu.png
ls -la *.png
