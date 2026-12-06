# CAD Hub update server

> **This page is Team 5919's own server** (a Steam Deck with Podman). Setting one up for another team: [docs/SETUP.md](../docs/SETUP.md).

Since CAD Hub 2.0 the server only hands out add-in updates. It serves:

| Path | Who | What |
|---|---|---|
| `/` | anyone | A front page saying what the server is (for people and web filters). |
| `/team-updates/` | the `team` account, password `JOCO_UPDATE_CODE` | `latest.json` and the newest installers. The code is built into the team's installer. `staged/` is never served. |
| `/admin` | mentors (Discord sign-in) | **Add-in**: upload and publish an installer, or release/discard the staged one. **Mentors**: who's a mentor. |
| `/admin/api/stage-addin` | `github-release` (password account) | Stages an installer (GitHub Actions on a `v*` tag, or by hand) until a mentor clicks **Release to students**. |

Everything else is denied. What 1.x's add-in called (`/svn`, `/catalog.json`, `/admin/api/*`, sign-in from SOLIDWORKS) is gone; its API calls get **410** with "This CAD Hub server only hands out updates now", which 1.x shows as an error. Deploy this only once everyone has updated to 2.0: 1.16 and earlier found updates through `/catalog.json`.

## Files

- `joco.py`: the mentor page and staging (`127.0.0.1:8092` inside the container; Apache passes the checked username in `X-Joco-User`, and the page otherwise uses its own signed Discord session cookie). Forms need same-origin requests plus a per-user token.
- `discord_auth.py`: Discord sign-in for the mentor page. Anyone in the team's Discord server can sign in; only mentors get past it. Membership is rechecked daily.
- `site.conf`: Apache. `entrypoint.sh`: writes the front page, builds the `team` account from `JOCO_UPDATE_CODE` at every start, runs the page and Apache.
- Config (`/etc/joco`, the `config/` folder on the Deck): `state.json` (mentors, published and staged installer; keys left from 1.x are kept and ignored), `users` (bcrypt), `discord*.json`, `public/updates/` (the installers).

Mentors from SSH: `podman exec joco-svn runuser -u www-data -- python3 /opt/joco/joco.py mentor add USER` (they sign in with Discord once first).

Staging a team installer by hand (when CI has no secrets):

```sh
podman cp JOCO-ROBOS-CAD-Setup-x.y.z.exe joco-svn:/tmp/setup.exe
podman exec -u www-data joco-svn python3 -c "import hashlib, sys; sys.path.insert(0, '/opt/joco'); import joco; d = open('/tmp/setup.exe', 'rb').read(); print(joco.stage_addin('JOCO-ROBOS-CAD-Setup-x.y.z.exe', d, hashlib.sha256(d).hexdigest()))"
```

Or just upload it on the Add-in page. **Never publish an installer built without `secrets\build.env`**: everyone who installs it loses FRCDesignLib and updates.

## Deck

Files are under `~/server/joco-cad` (`source/`, `config/`, `secrets/`, `backups/`). `joco-svn.service` (the name is from 1.x) runs the container on `127.0.0.1:8091`; HTTPS in front makes it `https://cad.team5919.org`. Settings come from `--env` and `--env-file` in the unit; secret files are mode 600 and never committed. The `data/` folder holds 1.x's SVN repositories; 2.0 never reads it (the Deck's unit may still mount it), so it's there if anyone needs an old file.

Deploy from a Windows or Linux checkout: `sh tools/deploy-server.sh vNN`. It builds a new image tag, keeps the previous one, and switches the unit (rollback steps are at the top of the script).

```sh
systemctl --user status joco-svn.service
podman logs --tail 30 joco-svn
```

## Backups

`joco-svn-backup.timer` copies `/etc/joco` (settings, mentors, published installers) and the deployed source each day into `~/server/joco-cad/backups`, keeping 14 days. `offsite-pull.sh` (`joco-offsite.service`/`.timer`) pulls each completed backup to a second computer over SSH and keeps 90 days. To restore: stop the service, `podman unshare cp -a backups/<stamp>/config/. config/`, start it (startup fixes ownership).

## Tests

- `python3 server/tests/discord_test.py`: Discord sign-in with Discord faked, no network.
- `python3 server/tests/admin_test.py`: front page, update feed, mentor page, staging, through Apache in a disposable container (`joco-test` on `127.0.0.1:18091`; CI shows how to start it). Never against the Deck.
