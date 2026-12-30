# Runs the debug build off screen: bash tools/look.sh "wait 2; check; shot bar.png". Pictures go in shots/.
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
mkdir -p "$ROOT/shots" && cd "$ROOT/shots"
E=$(ls -t ../src/Meridian/bin/Debug/*/win-x64/Meridian.exe | head -1)
timeout 90 "$E" --headless -c "$1" 2>&1 | cat
