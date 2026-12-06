#!/usr/bin/python3
"""CAD Hub update server: the mentor page's Add-in tab and the update feed the add-in reads.

Since CAD Hub 2.0 the add-in works on each computer by itself; the server only hands out updates. A mentor publishes an
installer here (or GitHub Actions stages one and a mentor releases it), and the newest one is offered to every add-in through
team-updates/ (svn.conf), behind the update code built into the team's installer.

`joco.py ensure` runs at container start. `joco.py serve` is the mentor page, listening only inside the container. Mentors sign
in with Discord (discord_auth.py); Apache forwards /admin with the username it verified for Basic sign-ins (only the GitHub
release account uses one, to stage installers).
"""
import fcntl
import hashlib
import hmac
import html
import json
import os
import re
import secrets
import shutil
import subprocess
import sys
import tempfile
import threading
import time
from email.parser import BytesParser
from email.policy import HTTP
from http.cookies import SimpleCookie
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import parse_qs, quote, urlsplit

import discord_auth

CONFIG = os.environ.get('JOCO_CONFIG', '/etc/joco')
USERS = os.path.join(CONFIG, 'users')
STATE = os.path.join(CONFIG, 'state.json')
SECRET = os.path.join(CONFIG, 'admin-secret')
UPDATES = os.path.join(CONFIG, 'public', 'updates')
INSTALLER = re.compile(r'^JOCO-ROBOS-CAD-Setup-(\d{1,4})\.(\d{1,4})\.(\d{1,4})\.exe$')
# The GitHub Actions account that stages installers. It can do nothing else.
PUBLISHER = 'github-release'
USERNAME = re.compile(r'^[a-z0-9][a-z0-9._-]{1,31}$')
MAX_UPLOAD = 100 * 1024 * 1024  # Cloudflare's request limit on the free plan.
SESSION_COOKIE = 'cadhub_session'  # The mentor page's Discord sign-in.
FLOW_COOKIE = 'cadhub_signin'  # Ties a mentor page sign-in to the browser that started it.

_mutex = threading.Lock()
_attempts = {}


class Refused(Exception):
    """A request that was understood but not allowed; shown to the mentor."""


def run(*args, stdin=None):
    result = subprocess.run(args, input=stdin, capture_output=True)
    if result.returncode != 0:
        raise Refused((result.stderr or result.stdout).decode('utf-8', 'replace').strip() or 'Command failed: ' + args[0])
    return result.stdout.decode('utf-8', 'replace')


class Locked:
    """Serialize changes across web threads and `podman exec` maintenance."""
    def __enter__(self):
        _mutex.acquire()
        self.handle = open(os.path.join(CONFIG, '.admin.lock'), 'w')
        fcntl.flock(self.handle, fcntl.LOCK_EX)

    def __exit__(self, *_):
        fcntl.flock(self.handle, fcntl.LOCK_UN)
        self.handle.close()
        _mutex.release()


def write_atomic(path, text, mode=0o640):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    fd, temp = tempfile.mkstemp(dir=os.path.dirname(path))
    with os.fdopen(fd, 'w') as handle:
        handle.write(text)
    os.chmod(temp, mode)
    os.replace(temp, path)


# ---------- state ----------

def load_state():
    """state.json: mentors, the published add-in, the staged one. Keys left by 1.x (seasons, standards…) are kept as they are."""
    try:
        with open(STATE) as handle:
            state = json.load(handle)
    except FileNotFoundError:
        state = {}
    state.setdefault('mentors', [])
    return state


def save_state(state):
    write_atomic(STATE, json.dumps(state, indent=2) + '\n')
    publish(state)


def publish(state):
    """team-updates/latest.json: the newest published installer, nothing else."""
    latest = os.path.join(UPDATES, 'latest.json')
    if state.get('addin'):
        write_atomic(latest, json.dumps(state['addin'], indent=2) + '\n', 0o644)
    elif os.path.exists(latest):
        os.remove(latest)


def ensure():
    """Container start: the page's secret and a consistent update feed."""
    with Locked():
        if not os.path.exists(SECRET):
            write_atomic(SECRET, secrets.token_hex(32), 0o600)
        save_state(load_state())


def users():
    try:
        with open(USERS) as handle:
            return sorted(line.split(':', 1)[0] for line in handle if ':' in line)
    except FileNotFoundError:
        return []


def _throttle(address, kind):
    # Generous: a whole team at school shares one public address. This only slows down scripts.
    now = time.time()
    key = kind + ':' + (address or '')
    recent = [t for t in _attempts.get(key, []) if now - t < 3600]
    if len(recent) >= 60:
        raise Refused('Too many attempts from this network. Try again in an hour.')
    _attempts[key] = recent + [now]


def set_password(user, secret):
    run('htpasswd', '-B', '-i', USERS, user, stdin=secret.encode())


def _add_mentor(user):
    state = load_state()
    if user not in state['mentors']:
        state['mentors'] = sorted(set(state['mentors']) | {user})
        save_state(state)


# What discord_auth needs from here; every call happens under Locked.
DISCORD_ACCOUNTS = {'users': lambda: set(users()), 'set_password': set_password, 'add_mentor': _add_mentor,
                    'mentors': lambda: set(load_state()['mentors']), 'locked': Locked}


def recheck_discord_forever():
    """Daily: anyone who left the team's Discord server loses access (never because Discord is down)."""
    while True:
        time.sleep(600)
        try:
            for name in discord_auth.recheck(DISCORD_ACCOUNTS):
                sys.stderr.write('admin: %s left the Discord server; signed out everywhere\n' % name)
        except Exception as exc:  # Keep checking tomorrow.
            sys.stderr.write('admin: Discord recheck failed: %r\n' % exc)


# ---------- installers ----------

def version_key(text):
    return tuple(int(x) for x in text.split('.'))


def check_installer(name, data, expected_sha=None):
    """Returns (version, sha256) for an installer that is safe to offer, or raises Refused."""
    match = INSTALLER.match(name)
    if not match:
        raise Refused('Use the file made by Build-Installer.ps1, named like JOCO-ROBOS-CAD-Setup-2.0.0.exe.')
    if not data.startswith(b'MZ'):
        raise Refused(name + ' is not a Windows program.')
    digest = hashlib.sha256(data).hexdigest()
    if expected_sha and digest != expected_sha.strip().lower():
        raise Refused('%s does not match the expected SHA-256 (got %s, %.1f MB). The upload was probably incomplete; try again.'
                      % (name, digest, len(data) / 1048576.0))
    version = '.'.join(match.groups())
    current = load_state().get('addin')
    if current and version_key(version) <= version_key(current['version']):
        raise Refused('Version %s is not newer than the published %s. Bump <Version> in the .csproj and rebuild.' % (version, current['version']))
    return version, digest


def store(folder, name, data):
    os.makedirs(folder, exist_ok=True)
    with tempfile.NamedTemporaryFile(dir=folder, delete=False) as handle:
        handle.write(data)
    os.chmod(handle.name, 0o644)
    os.replace(handle.name, os.path.join(folder, name))


def release_addin(name, data):
    version, digest = check_installer(name, data)
    store(UPDATES, name, data)
    state = load_state()
    state['addin'] = {'version': version, 'file': name, 'sha256': digest, 'required': False, 'size': len(data)}
    state.pop('staged_addin', None)
    save_state(state)
    # Keep the three newest installers so add-ins mid-download are not cut off.
    old = sorted((f for f in os.listdir(UPDATES) if INSTALLER.match(f)), key=lambda f: version_key('.'.join(INSTALLER.match(f).groups())))
    for stale in old[:-3]:
        os.remove(os.path.join(UPDATES, stale))
    shutil.rmtree(os.path.join(UPDATES, 'staged'), ignore_errors=True)
    return 'Published CAD Hub %s. Every copy with the update code is offered it within an hour.' % version


def stage_addin(name, data, expected_sha):
    """Called by GitHub Actions: holds a verified installer until a mentor releases it."""
    if not expected_sha:
        raise Refused('Missing SHA-256.')
    version, digest = check_installer(name, data, expected_sha)
    shutil.rmtree(os.path.join(UPDATES, 'staged'), ignore_errors=True)
    os.makedirs(os.path.join(UPDATES, 'staged'), mode=0o700)
    store(os.path.join(UPDATES, 'staged'), name, data)
    state = load_state()
    state['staged_addin'] = {'version': version, 'file': name, 'sha256': digest, 'size': len(data), 'at': time.strftime('%Y-%m-%d %H:%M UTC', time.gmtime())}
    save_state(state)
    return 'Staged %s for mentor release.' % version


def publish_addin(fields):
    uploads = fields.get('files', [])
    if len(uploads) != 1:
        raise Refused('Choose one JOCO-ROBOS-CAD-Setup-x.y.z.exe file.')
    name, data = os.path.basename(uploads[0][0].replace('\\', '/')), uploads[0][1]
    check_installer(name, data, fields.get('sha256', b'').decode('ascii', 'replace') or None)
    return release_addin(name, data)


# ---------- actions (all run under Locked) ----------

def act(user, form):
    state = load_state()
    action = form.get('action', '')
    if action == 'toggle-mentor':
        name = form.get('username', '')
        if name not in users():
            raise Refused('Unknown user.')
        if name == user:
            raise Refused('You cannot remove your own mentor role.')
        if name == PUBLISHER:
            raise Refused(PUBLISHER + ' is the GitHub release uploader and cannot be a mentor.')
        state['mentors'] = sorted(set(state['mentors']) ^ {name})
        save_state(state)
        return name + (' is now a mentor.' if name in state['mentors'] else ' is no longer a mentor.')
    if action in ('release-staged', 'discard-staged'):
        staged = state.get('staged_addin')
        if not staged:
            raise Refused('Nothing is staged.')
        if action == 'discard-staged':
            shutil.rmtree(os.path.join(UPDATES, 'staged'), ignore_errors=True)
            state.pop('staged_addin', None)
            save_state(state)
            return 'Discarded staged ' + staged['version'] + '.'
        with open(os.path.join(UPDATES, 'staged', staged['file']), 'rb') as handle:
            data = handle.read()
        if hashlib.sha256(data).hexdigest() != staged['sha256']:
            raise Refused('The staged file changed on the server. Discard it and stage it again.')
        return release_addin(staged['file'], data)
    raise Refused('Unknown action.')


# ---------- web page ----------

STYLE = '''
:root{--bg:#f6f7f9;--card:#fff;--ink:#16181d;--muted:#5d6470;--line:#dde1e7;--accent:#1f5fbf;--ok:#1d7a46;--warn:#9a5b00;--bad:#b3261e}
@media (prefers-color-scheme:dark){:root{--bg:#121417;--card:#1b1e23;--ink:#e8eaee;--muted:#9aa2ad;--line:#2c3139;--accent:#79a8f0;--ok:#5cc28a;--warn:#e0a84a;--bad:#f08079}}
*{box-sizing:border-box}body{margin:0;background:var(--bg);color:var(--ink);font:15px/1.45 system-ui,-apple-system,Segoe UI,sans-serif}
header{display:flex;gap:20px;align-items:center;flex-wrap:wrap;padding:14px 20px;border-bottom:1px solid var(--line);background:var(--card)}
header b{font-size:17px}nav a{margin-right:14px;color:var(--muted);text-decoration:none}nav a.on{color:var(--ink);font-weight:600}
main{max-width:1050px;margin:0 auto;padding:20px 16px}section{background:var(--card);border:1px solid var(--line);border-radius:10px;padding:16px 18px;margin-bottom:18px}
h2{font-size:16px;margin:0 0 12px}table{width:100%;border-collapse:collapse}td,th{text-align:left;padding:7px 8px;border-top:1px solid var(--line);vertical-align:top}
th{color:var(--muted);font-weight:500;font-size:13px;border-top:0}.muted{color:var(--muted)}.tag{font-size:12px;padding:1px 7px;border-radius:9px;border:1px solid var(--line)}
.ok{color:var(--ok)}.warn{color:var(--warn)}.bad{color:var(--bad)}form.inline{display:inline}
input,select,button{font:inherit;padding:6px 9px;border:1px solid var(--line);border-radius:6px;background:var(--bg);color:var(--ink)}
button{cursor:pointer;background:var(--card)}button.primary{background:var(--accent);border-color:var(--accent);color:#fff}
a.button{display:inline-block;padding:9px 16px;border-radius:6px;text-decoration:none;font-weight:600}a.button.primary{background:#5865F2;color:#fff}
.row{display:flex;gap:8px;flex-wrap:wrap;align-items:center;margin-top:8px}.notice{padding:10px 14px;border-radius:8px;margin-bottom:16px;border:1px solid var(--line);background:var(--card)}
code{font-size:13px}.scroll{overflow-x:auto}
'''


def esc(value):
    return html.escape(str(value), quote=True)


class Admin(BaseHTTPRequestHandler):
    server_version = 'JocoAdmin'

    def log_message(self, fmt, *args):
        sys.stderr.write('admin: %s %s\n' % (self.headers.get('X-Joco-User', '-'), fmt % args))

    @property
    def user(self):
        # A Basic sign-in checked by Apache comes first. The browser's Discord session only counts for the pages, never the API.
        verified = self.headers.get('X-Joco-User', '')
        if verified or urlsplit(self.path).path.startswith('/admin/api/'):
            return verified
        if not hasattr(self, '_session_user'):
            morsel = self.cookie(SESSION_COOKIE)
            self._session_user = (discord_auth.read_session(morsel) if morsel else None) or ''
            if self._session_user and self._session_user not in users():
                self._session_user = ''
        return self._session_user

    def cookie(self, name):
        jar = SimpleCookie()
        try:
            jar.load(self.headers.get('Cookie', ''))
        except Exception:
            return None
        return jar[name].value if name in jar else None

    def token(self):
        with open(SECRET) as handle:
            return hmac.new(handle.read().encode(), self.user.encode(), hashlib.sha256).hexdigest()

    def guard(self):
        state = load_state()
        if not self.user:
            self.sign_in_page()
            return None
        if self.user not in state['mentors']:
            self.page('Mentors only', '<section><h2>Mentors only</h2><p>This page is for mentors. Students just use CAD Hub in SOLIDWORKS.</p></section>', '', status=403)
            return None
        return state

    def do_GET(self):
        path = urlsplit(self.path).path
        if path == '/account/discord/start':
            return self.discord_start()
        if path == '/account/discord/callback':
            return self.discord_callback()
        state = self.guard()
        if state is None:
            return
        path = path.rstrip('/')
        if path == '/admin':
            return self.redirect('/admin/addin')
        query = parse_qs(urlsplit(self.path).query)
        pages = {'/admin/addin': ('Add-in', self.addin_page), '/admin/mentors': ('Mentors', self.mentors_page)}
        if path not in pages:
            self.send_error(404)
            return
        banner = ''
        if query.get('ok'):
            banner = '<div class="notice ok">' + esc(query['ok'][0]) + '</div>'
        if query.get('error'):
            banner = '<div class="notice bad">' + esc(query['error'][0]) + '</div>'
        title, render = pages[path]
        self.page(title, banner + render(state), path)

    def do_POST(self):
        path = urlsplit(self.path).path
        if path == '/admin/api/stage-addin':
            return self.stage()
        if path == '/admin/signout':
            return self.sign_out()
        if path.startswith('/admin/api/') or path.startswith('/account/'):
            # Robot sharing, sign-in from SOLIDWORKS and diagnostics uploads ended with CAD Hub 2.0.
            return self.reply(410, 'This CAD Hub server only hands out updates now. Install CAD Hub 2.0 or newer (ask a mentor).')
        state = self.guard()
        if state is None:
            return
        back = path.rstrip('/')
        if back not in ('/admin/addin', '/admin/mentors'):
            back = '/admin/addin'
        try:
            # Browsers resend cookies and Basic credentials automatically: require same-origin plus a per-user token.
            if not self.same_origin():
                raise Refused('Request blocked: it did not come from this page.')
            length = int(self.headers.get('Content-Length', '0'))
            if length > MAX_UPLOAD + 65536:
                raise Refused('Upload is larger than 100 MB.')
            raw = self.rfile.read(length)
            kind = self.headers.get('Content-Type', '')
            if kind.startswith('multipart/form-data'):
                fields = self.multipart(kind, raw)
                if not hmac.compare_digest(fields.get('token', b'').decode(), self.token()):
                    raise Refused('Your page expired. Reload and try again.')
                with Locked():
                    message = publish_addin(fields)
            else:
                form = {k: v[0] for k, v in parse_qs(raw.decode('utf-8'), keep_blank_values=True).items()}
                if not hmac.compare_digest(form.get('token', ''), self.token()):
                    raise Refused('Your page expired. Reload and try again.')
                with Locked():
                    message = act(self.user, form)
            self.redirect(back + '?ok=' + quote(message))
        except Refused as exc:
            self.redirect(back + '?error=' + quote(str(exc)[:600]))

    def stage(self):
        # Only the GitHub release account; it has no mentor page.
        if self.user != PUBLISHER:
            return self.reply(403, 'Only the GitHub release account can stage installers.')
        try:
            length = int(self.headers.get('Content-Length', '0'))
            if length > MAX_UPLOAD:
                raise Refused('Installer is larger than 100 MB.')
            data = self.rfile.read(length)
            with Locked():
                message = stage_addin(os.path.basename(self.headers.get('X-Joco-File', '')), data, self.headers.get('X-Joco-Sha256', ''))
            self.reply(200, message)
        except Refused as exc:
            self.reply(400, str(exc))

    def address(self):
        return self.headers.get('CF-Connecting-IP') or self.headers.get('X-Forwarded-For', '').split(',')[0].strip() or self.client_address[0]

    def same_origin(self):
        origin = self.headers.get('Origin') or self.headers.get('Referer') or ''
        host = self.headers.get('X-Forwarded-Host', self.headers.get('Host', '')).split(',')[0].strip()
        return urlsplit(origin).netloc == host

    def discord_start(self):
        query = parse_qs(urlsplit(self.path).query)
        if query.get('kind', ['web'])[0] != 'web':
            return self.message_page('Not needed any more', 'CAD Hub 2.0 has nothing to sign in to. Install the newest CAD Hub (ask a mentor).', status=410)
        try:
            _throttle(self.address(), 'discord')
            state, url = discord_auth.start('web')
        except (Refused, discord_auth.DiscordError) as exc:
            return self.message_page('Sign-in problem', str(exc), status=400)
        self.send_response(303)
        self.send_header('Location', url)
        self.send_header('Cache-Control', 'no-store')
        self.send_header('Referrer-Policy', 'no-referrer')
        # Ties the sign-in to this browser: someone else's Discord approval can't sign it in.
        self.send_header('Set-Cookie', '%s=%s; Path=/account/discord; Max-Age=%d; HttpOnly; Secure; SameSite=Lax' % (
            FLOW_COOKIE, state, discord_auth.FLOW_SECONDS))
        self.send_header('Content-Length', '0')
        self.end_headers()

    def discord_callback(self):
        query = parse_qs(urlsplit(self.path).query)
        state = query.get('state', [''])[0]
        pending = discord_auth.flow(state)
        if not pending or pending['kind'] != 'web' or not hmac.compare_digest(self.cookie(FLOW_COOKIE) or '', state):
            return self.message_page('Sign-in problem', 'Open the mentor page and sign in again in this browser.', status=400)
        try:
            _, user, _ = discord_auth.finish(state, query.get('code', [''])[0], query.get('error', [''])[0], DISCORD_ACCOUNTS)
        except discord_auth.DiscordError as exc:
            return self.message_page('Not signed in', str(exc), status=403)
        self.send_response(303)
        self.send_header('Location', '/admin/addin')
        self.send_header('Cache-Control', 'no-store')
        self.send_header('Set-Cookie', '%s=; Path=/account/discord; Max-Age=0; HttpOnly; Secure; SameSite=Lax' % FLOW_COOKIE)
        self.send_header('Set-Cookie', '%s=%s; Path=/admin; Max-Age=%d; HttpOnly; Secure; SameSite=Lax' % (
            SESSION_COOKIE, discord_auth.make_session(user), discord_auth.SESSION_SECONDS))
        self.send_header('Content-Length', '0')
        self.end_headers()

    def sign_out(self):
        if not self.same_origin():
            return self.reply(403, 'Request blocked: it did not come from this page.')
        self.send_response(303)
        self.send_header('Location', '/admin')
        self.send_header('Set-Cookie', '%s=; Path=/admin; Max-Age=0; HttpOnly; Secure; SameSite=Lax' % SESSION_COOKIE)
        self.send_header('Content-Length', '0')
        self.end_headers()

    def sign_in_page(self):
        if discord_auth.configured():
            body = ('<section><h2>Sign in</h2><p>Mentors sign in with Discord. You need to be in %s.</p>'
                    '<p><a class="button primary" href="/account/discord/start?kind=web">Sign in with Discord</a></p></section>') % esc(
                discord_auth.settings()['guild_name'])
        else:
            body = "<section><h2>Sign in</h2><p>Discord sign-in isn't set up on this server yet (see docs/SETUP.md).</p></section>"
        self.page('Sign in', body, '', nav=False)

    def message_page(self, title, text, status=200):
        self.page(title, '<section><h2>%s</h2><p>%s</p></section>' % (esc(title), esc(text)), '', status=status, nav=False)

    def reply(self, status, text):
        data = (text + '\n').encode()
        self.send_response(status)
        self.send_header('Content-Type', 'text/plain; charset=utf-8')
        self.send_header('Content-Length', str(len(data)))
        self.end_headers()
        self.wfile.write(data)

    @staticmethod
    def multipart(kind, raw):
        message = BytesParser(policy=HTTP).parsebytes(b'Content-Type: ' + kind.encode() + b'\r\n\r\n' + raw)
        fields = {'files': []}
        for part in message.iter_parts():
            name = part.get_param('name', header='content-disposition')
            if part.get_filename():
                if part.get_filename().strip():
                    fields['files'].append((part.get_filename(), part.get_payload(decode=True)))
            elif name:
                fields[name] = part.get_payload(decode=True) or b''
        return fields

    def redirect(self, location):
        self.send_response(303)
        self.send_header('Location', location)
        self.send_header('Content-Length', '0')
        self.end_headers()

    def page(self, title, body, current, status=200, nav=True):
        links = [] if not nav else [('/admin/addin', 'Add-in'), ('/admin/mentors', 'Mentors')]
        nav = ''.join('<a href="%s"%s>%s</a>' % (h, ' class="on"' if h == current else '', t) for h, t in links)
        account = ''
        if links and self.user:
            account = esc(self.user)
            if not self.headers.get('X-Joco-User'):  # A Discord session can sign out; a browser's Basic sign-in can't.
                account += ' <form class="inline" method="post" action="/admin/signout"><button>Sign out</button></form>'
        text = ('<!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">'
                '<title>%s · CAD Hub</title><style>%s</style></head><body><header><b>CAD Hub</b><nav>%s</nav>'
                '<span class="muted">%s</span></header><main>%s</main></body></html>') % (esc(title), STYLE, nav, account, body)
        data = text.encode()
        self.send_response(status)
        self.send_header('Content-Type', 'text/html; charset=utf-8')
        self.send_header('Content-Length', str(len(data)))
        self.send_header('Cache-Control', 'no-store')
        self.send_header('X-Frame-Options', 'DENY')
        self.send_header('Content-Security-Policy', "default-src 'none'; style-src 'unsafe-inline'; form-action 'self'")
        self.end_headers()
        self.wfile.write(data)

    def form(self, action, fields, label, primary=False):
        hidden = ''.join('<input type="hidden" name="%s" value="%s">' % (esc(k), esc(v)) for k, v in fields.items())
        return ('<form class="inline" method="post"><input type="hidden" name="token" value="%s"><input type="hidden" name="action" value="%s">%s'
                '<button%s>%s</button></form>') % (self.token(), esc(action), hidden, ' class="primary"' if primary else '', esc(label))

    def addin_page(self, state):
        current = state.get('addin')
        if current:
            info = '<p>Published: <b>%s</b> (%s, %.1f MB)</p><p class="muted">SHA-256 <code>%s</code></p>' % (
                esc(current['version']), esc(current['file']), current.get('size', 0) / 1048576.0, esc(current['sha256']))
        else:
            info = '<p class="muted">Nothing published yet. Everyone keeps whatever version they installed.</p>'
        staged = state.get('staged_addin')
        if staged:
            staged_html = ('<p><b>%s</b>, staged %s (%.1f MB, SHA-256 verified <code>%s…</code>)</p><div class="row">%s %s</div>') % (
                esc(staged['version']), esc(staged.get('at', '')), staged['size'] / 1048576.0, esc(staged['sha256'][:16]),
                self.form('release-staged', {}, 'Release to students', primary=True), self.form('discard-staged', {}, 'Discard'))
        else:
            staged_html = '<p class="muted">Nothing waiting.</p>'
        upload_form = ('<form method="post" enctype="multipart/form-data" class="row"><input type="hidden" name="token" value="%s">'
                       '<input type="file" name="files" accept=".exe" required>'
                       '<input name="sha256" placeholder="SHA-256 that Build-Installer.ps1 printed (recommended)" size="44" pattern="[0-9a-fA-F]{64}" aria-label="Expected SHA-256">'
                       '<button class="primary">Publish</button></form>'
                       '<p class="muted">Build the team installer with <code>scripts\\Build-Installer.ps1</code> (with <code>secrets\\build.env</code>, so it has the '
                       'Onshape key and update code) and upload it here. Every copy of CAD Hub with the update code offers it within an hour; '
                       'it installs when SOLIDWORKS closes and SOLIDWORKS reopens. <b>Never publish an installer built without the secrets</b>: '
                       'everyone who installs it loses FRCDesignLib and updates.</p>') % self.token()
        return ('<section><h2>CAD Hub add-in</h2>%s</section><section><h2>Staged</h2>%s</section>'
                '<section><h2>Upload</h2>%s</section>') % (info, staged_html, upload_form)

    def mentors_page(self, state):
        discord = {a['user']: a for a in discord_auth.load()['accounts'].values()}
        rows = ''
        for name in users():
            if name == PUBLISHER:
                continue
            mentor = name in state['mentors']
            account = discord.get(name)
            who = 'Discord <b>%s</b>' % esc(account.get('discord', '')) if account else '<span class="muted">password account</span>'
            action = '' if name == self.user else self.form('toggle-mentor', {'username': name}, 'Remove mentor' if mentor else 'Make mentor')
            rows += '<tr><td><b>%s</b>%s</td><td>%s</td><td>%s</td></tr>' % (
                esc(name), ' <span class="tag">mentor</span>' if mentor else '', who, action)
        guild = esc(discord_auth.settings()['guild_name'])
        return ('<section><h2>Mentors</h2><p class="muted">Anyone in %s can sign in here with Discord, but only mentors get past the sign-in. '
                'Someone who leaves the Discord server loses access within a day.</p><div class="scroll"><table>'
                '<tr><th>User</th><th>Signs in with</th><th></th></tr>%s</table></div></section>') % (
                    guild, rows or '<tr><td colspan="3" class="muted">Nobody yet.</td></tr>')


def serve():
    server = ThreadingHTTPServer(('127.0.0.1', int(os.environ.get('JOCO_ADMIN_PORT', '8092'))), Admin)
    if discord_auth.configured():
        threading.Thread(target=recheck_discord_forever, daemon=True).start()
    server.serve_forever()


if __name__ == '__main__':
    command = sys.argv[1:2] or ['']
    if command == ['ensure']:
        ensure()
    elif command == ['serve']:
        serve()
    elif command == ['mentor'] and len(sys.argv) == 4 and sys.argv[2] in ('add', 'remove'):
        with Locked():
            state = load_state()
            if sys.argv[3] not in users():
                sys.exit('Unknown user: ' + sys.argv[3] + ' (they sign in with Discord once first)')
            state['mentors'] = sorted((set(state['mentors']) | {sys.argv[3]}) if sys.argv[2] == 'add' else (set(state['mentors']) - {sys.argv[3]}))
            save_state(state)
        print('Mentors: ' + ', '.join(state['mentors']))
    else:
        sys.exit('usage: joco.py ensure | serve | mentor add|remove USER')
