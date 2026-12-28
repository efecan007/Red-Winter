#!/bin/zsh
# Double-click: serves the web version to phones on the same Wi-Fi until the window is closed (and keeps the Mac awake).
cd "$(dirname "$0")/.." && exec caffeinate -i python3 Tools/web_server.py
