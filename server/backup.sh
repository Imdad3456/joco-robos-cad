#!/bin/sh
set -eu
# Daily backup of the update server: its settings, the mentor list and the published installers (all in /etc/joco).
# JOCO_HOME: the server's folder (Team 5919's Deck: ~/server/joco-cad). JOCO_ENGINE: podman or docker (default: whichever exists).
home="${JOCO_HOME:-$HOME/server/joco-cad}"
engine="${JOCO_ENGINE:-$(command -v podman >/dev/null 2>&1 && echo podman || echo docker)}"
backup_root="$home/backups"
mkdir -p "$backup_root"
chmod 700 "$backup_root"
exec 9>"$backup_root/.lock"
flock -n 9 || exit 0
stamp=$(date -u +%Y%m%dT%H%M%SZ)
destination="$backup_root/$stamp"
# Config files belong to the container's web user; read them from inside. Restore: copy back, restart (startup fixes ownership).
mkdir -m 700 "$destination"
mkdir -m 700 "$destination/config"
$engine exec joco-svn tar -C /etc/joco -cf - . | tar -xf - -C "$destination/config"
[ -s "$destination/config/state.json" ] || { echo "Backup $stamp has no state.json" >&2; exit 1; }
# The server's source as deployed, when it's kept next to the data (Team 5919's Deck).
[ -d "$home/source" ] && cp -a "$home/source" "$destination/source"
touch "$destination/COMPLETE"
printf 'Backup: %s\n' "$destination"
# Keep completed daily backups for 14 days; leave failed/incomplete backups for review.
find "$backup_root" -mindepth 2 -maxdepth 2 -name COMPLETE -mtime +14 -print | while IFS= read -r marker; do
    rm -rf "${marker%/COMPLETE}"
done
