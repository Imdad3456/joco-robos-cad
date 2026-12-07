# Set up CAD Hub for your team

CAD Hub 2.0 is just a SOLIDWORKS add-in: students install it and use it, with nothing to sign in to. A mentor does two things:

1. **Build the team's installer** with your Onshape key (for FRCDesignLib) and an update code built in: [docs/DEVELOPING.md](DEVELOPING.md#the-teams-installer-onshape-key-and-update-code). Hand it to your students yourself; never post it publicly.
2. **Optional: run a small server for automatic updates.** Without one, students keep the version they installed until you hand out a new installer.

## The update server

The server is the `server/` folder: a Docker container with Apache and the mentor page. For 2.0 it does one job: it holds the newest installer a mentor published, in `team-updates/`, behind the update code. (It also still has 1.x's robot sharing, which 2.0 doesn't use.)

### What you need

- **A computer that stays on**, running Linux with Docker or Podman. An old laptop is plenty (Team 5919 uses a Steam Deck).
- **A web address with HTTPS**, such as `cad.yourteam.org`. A domain on Cloudflare with a free Cloudflare Tunnel is the easiest: no router changes.
- **A Discord server for your team**, for signing in to the mentor page.

### 1. Start it

```bash
git clone https://github.com/Imdad3456/joco-robos-cad.git
cd joco-robos-cad/server
cp team.env.example team.env
nano team.env          # your web address, team name, JOCO_UPDATE_CODE, and the Discord settings (step 2)
docker compose up -d --build
```

`JOCO_UPDATE_CODE` is any long random text, for example from `openssl rand -base64 32`. It must be the same as in your `secrets\build.env` when you build the installer. Check the server answers with `curl -s http://127.0.0.1:8091/ | head`. Settings live in `server/config`; back that folder up.

### 2. Discord sign-in for the mentor page

1. At https://discord.com/developers/applications, **New Application**. Under **OAuth2**, copy the **Client ID**, **Reset Secret** and copy the secret, and **Add Redirect**: `https://cad.yourteam.org/account/discord/callback`.
2. In `team.env`, fill in `DISCORD_CLIENT_ID`, `DISCORD_CLIENT_SECRET`, `DISCORD_GUILD_ID` (your team's server), `DISCORD_GUILD_NAME`, and `DISCORD_MENTOR_IDS` with your own Discord user id (comments in the file say where to find each).
3. `docker compose up -d` again.

### 3. Put it on the internet with HTTPS

**Cloudflare Tunnel:** add your domain to a free Cloudflare account; **Zero Trust → Networks → Tunnels → Create a tunnel** (cloudflared), install `cloudflared` on the server with the command it shows, and add a **public hostname**: `cad.yourteam.org`, service `HTTP`, URL `localhost:8091`.

**Or your own reverse proxy** (Caddy, nginx): send `cad.yourteam.org` to `http://127.0.0.1:8091`. With Caddy: `cad.yourteam.org { reverse_proxy 127.0.0.1:8091 }`. Allow uploads up to 100 MB.

Then `https://cad.yourteam.org/admin` offers **Sign in with Discord** and opens the mentor page.

### 4. Point the add-in at it

The add-in looks for updates at `https://cad.team5919.org/` unless told otherwise. For your own server, set the registry value `Server` (string, `https://cad.yourteam.org/`) under `HKEY_CURRENT_USER\Software\JOCO ROBOS\CAD` on each computer, or under `HKEY_LOCAL_MACHINE` for every Windows user (school IT can do this). Or change `DefaultServer` in `src/JocoRobos.Cad/UpdateFeed.cs` before building.

### 5. Publish a version

On `https://cad.yourteam.org/admin` → **Add-in** → **Upload manually**: choose the team installer, paste the SHA-256 that `Build-Installer.ps1` printed, and click **Publish**. Within an hour every copy with the update code offers it.

## Updating the server

```bash
cd joco-robos-cad && git pull
cd server && docker compose up -d --build
```
