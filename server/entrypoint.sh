#!/bin/sh
set -eu
# Per-team settings (see docs/SETUP.md). Every one has a default, so a server started without them still runs.
export JOCO_SERVER_NAME="${JOCO_SERVER_NAME:-localhost}"
JOCO_TEAM_NAME="${JOCO_TEAM_NAME:-A FIRST Robotics Competition team}"
# The public front page names the team.
JOCO_TEAM_NAME="$JOCO_TEAM_NAME" python3 -c 'import html, os, sys; sys.stdout.write(open("/opt/joco/www/index.html").read().replace("{{TEAM}}", html.escape(os.environ["JOCO_TEAM_NAME"])))' \
    > /var/www/joco/index.html
mkdir -p /etc/joco/public/updates
touch /etc/joco/users
# The update feed's one account (team-updates/ in site.conf), rebuilt from JOCO_UPDATE_CODE at every start; read from stdin so
# the code never appears in a process list. No code: an empty file, so nobody gets in.
if [ -n "${JOCO_UPDATE_CODE:-}" ]; then
    printf '%s\n' "$JOCO_UPDATE_CODE" | htpasswd -i -B -c /etc/joco/team-updates.users team 2>/dev/null
else
    : > /etc/joco/team-updates.users
fi
chmod 600 /etc/joco/team-updates.users
# The admin service (www-data) manages the mentor list and published installers; Apache reads them.
chown -R www-data:www-data /etc/joco
chmod 600 /etc/joco/users
runuser -u www-data -- python3 /opt/joco/joco.py ensure
# Keep the mentor page running; the update feed does not depend on it.
(while true; do runuser -u www-data -- python3 /opt/joco/joco.py serve || true; sleep 3; done) &
exec apachectl -D FOREGROUND
