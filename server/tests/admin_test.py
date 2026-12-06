# Disposable-container test of the update-only server (CAD Hub 2.0): front page, update feed, mentor page, staging.
# Needs a test container named joco-test on 127.0.0.1:18091 started with JOCO_UPDATE_CODE=teamcode123, users mentor1/mentorpass123
# (a mentor), sarah/sarahpass123 and github-release/releasepass123. Never run against the Deck.
import base64, hashlib, json, re, subprocess, urllib.error, urllib.parse, urllib.request, uuid
BASE = 'http://127.0.0.1:18091'
M = ('mentor1', 'mentorpass123'); U = ('sarah', 'sarahpass123'); P = ('github-release', 'releasepass123'); T = ('team', 'teamcode123')
n = 0


def check(cond, msg):
    global n
    if not cond:
        raise SystemExit('FAIL: ' + msg)
    n += 1


def req(path, user=None, pw=None, data=None, origin=BASE, ctype=None, headers=None):
    r = urllib.request.Request(BASE + path, data=data)
    if user:
        r.add_header('Authorization', 'Basic ' + base64.b64encode(f'{user}:{pw}'.encode()).decode())
    if data is not None and origin:
        r.add_header('Origin', origin)
    if ctype:
        r.add_header('Content-Type', ctype)
    for k, v in (headers or {}).items():
        r.add_header(k, v)

    class NoRedirect(urllib.request.HTTPRedirectHandler):
        def redirect_request(self, *a):
            return None
    try:
        resp = urllib.request.build_opener(NoRedirect).open(r)
        return resp.status, resp.headers, resp.read()
    except urllib.error.HTTPError as e:
        return e.code, e.headers, e.read()


def text(path, *a, **k):
    s, h, b = req(path, *a, **k)
    return s, h, b.decode(errors='replace')


def token(path, user=M):
    return re.search(r'name="token" value="([0-9a-f]+)"', text(path, *user)[2]).group(1)


def post(path, fields, user=M, origin=BASE):
    s, h, _ = req(path, *user, data=urllib.parse.urlencode(dict(fields, token=token(path, user))).encode(), origin=origin,
                  ctype='application/x-www-form-urlencoded')
    return s, urllib.parse.unquote(h.get('Location', ''))


def installer(version, size=4096):
    # Inno Setup installers start with MZ; the server checks the name, the size and the SHA-256, not what's inside.
    data = b'MZ' + bytes((i * 7 + len(version)) % 256 for i in range(size))
    return 'JOCO-ROBOS-CAD-Setup-%s.exe' % version, data, hashlib.sha256(data).hexdigest()


def upload(name, data, sha=''):
    boundary = uuid.uuid4().hex
    body = (f'--{boundary}\r\nContent-Disposition: form-data; name="token"\r\n\r\n{token("/admin/addin")}\r\n'
            f'--{boundary}\r\nContent-Disposition: form-data; name="sha256"\r\n\r\n{sha}\r\n'
            f'--{boundary}\r\nContent-Disposition: form-data; name="files"; filename="{name}"\r\nContent-Type: application/octet-stream\r\n\r\n'
            ).encode() + data + f'\r\n--{boundary}--\r\n'.encode()
    s, h, _ = req('/admin/addin', *M, data=body, ctype='multipart/form-data; boundary=' + boundary)
    return urllib.parse.unquote(h.get('Location', ''))


def stage(name, data, sha, user=P):
    return text('/admin/api/stage-addin', *user, data=data, origin=None, ctype='application/octet-stream',
                headers={'X-Joco-File': name, 'X-Joco-Sha256': sha})


# Public: the front page (escaped team name) and its pictures. Everything 1.x served is gone.
s, _, page = text('/')
check(s == 200 and 'Team 5919 &lt;test&gt;' in page and '{{TEAM}}' not in page and 'setup code' not in page, 'front page ' + str(s))
check(all(req(p)[0] == 200 for p in ('/robots.txt', '/logo.png', '/icon.png')), 'front page files')
for gone in ('/svn/', '/catalog.json', '/library/', '/updates/latest.json'):
    check(req(gone, *M)[0] in (403, 404), '1.x path is gone: ' + gone)

# The update feed: only "team" with the update code; nothing published yet.
check(req('/team-updates/latest.json')[0] == 401, 'feed needs the update code')
check(req('/team-updates/latest.json', 'team', 'wrong')[0] == 401, 'wrong update code')
check(req('/team-updates/latest.json', *M)[0] == 401, 'a mentor account is not the feed account')
check(req('/team-updates/latest.json', *T)[0] == 404, 'nothing published yet')

# The mentor page: Discord sign-in page for nobody, 403 for a student, Add-in and Mentors for a mentor.
s, h, b = text('/admin/addin')
check(s == 200 and 'Sign in' in b and 'WWW-Authenticate' not in h and 'Release to students' not in b, 'anonymous: sign-in page only')
s, _, b = text('/admin/addin', headers={'X-Joco-User': 'mentor1'})
check('Sign in' in b and 'Upload' not in b, 'a forged X-Joco-User header is ignored')
check(req('/admin/addin', *U)[0] == 403, 'student is not a mentor')
check(req('/admin/addin', 'sarah', 'wrong')[0] == 401, 'wrong password')
s, h, _ = req('/admin', *M)
check(s == 303 and h['Location'].endswith('/admin/addin'), '/admin goes to the Add-in page')
s, _, b = text('/admin/addin', *M)
check(s == 200 and 'Nothing published yet' in b and 'Mentors' in b and 'Seasons' not in b and 'Locks' not in b, 'Add-in page')
s, _, b = text('/admin/mentors', *M)
check(s == 200 and 'sarah' in b and 'github-release' not in b, 'Mentors page lists accounts, not the uploader')
check(req('/admin/locks', *M)[0] == 404 and req('/admin/users', *M)[0] == 404, 'old pages are gone')

# Everything the 1.x add-in called answers 410 with a plain message.
for path in ('/admin/api/heartbeat', '/admin/api/frcdesign/catalog', '/account/setup', '/account/discord/poll'):
    s, _, b = text(path, *U, data=b'{}', origin=None, headers={'X-Joco-Client': 'addin'})
    check(s == 410 and 'only hands out updates' in b, '410 for ' + path + ' ' + str(s))
check(req('/account/discord/start?kind=addin&challenge=' + 'A' * 43)[0] == 410, 'add-in Discord sign-in is gone')

# Forms: same origin and the page's token.
s, loc = post('/admin/mentors', {'action': 'toggle-mentor', 'username': 'sarah'}, origin='https://evil.example')
check('did not come' in loc, 'cross-origin post refused')
s, h, _ = req('/admin/mentors', *M, data=b'action=toggle-mentor&username=sarah&token=bad', ctype='application/x-www-form-urlencoded')
check('expired' in urllib.parse.unquote(h['Location']), 'bad token refused')
s, loc = post('/admin/mentors', {'action': 'toggle-mentor', 'username': 'mentor1'}); check('your own' in loc, 'cannot remove yourself')
s, loc = post('/admin/mentors', {'action': 'toggle-mentor', 'username': 'github-release'}); check('uploader' in loc, 'uploader never a mentor')
s, loc = post('/admin/mentors', {'action': 'toggle-mentor', 'username': 'sarah'}); check('now a mentor' in loc, 'make mentor ' + loc)
check(req('/admin/addin', *U)[0] == 200, 'the new mentor gets in')
s, loc = post('/admin/mentors', {'action': 'toggle-mentor', 'username': 'sarah'}); check('no longer' in loc, 'remove mentor')
check(req('/admin/addin', *U)[0] == 403, 'and is out again')

# Upload and publish by hand.
name, data, sha = installer('2.0.0')
check('SHA-256' in upload(name, data, 'ab' * 32), 'wrong SHA-256 refused')
check('error=' in upload('setup.exe', data), 'wrong file name refused')
loc = upload(name, data, sha); check('Published CAD Hub 2.0.0' in loc, 'publish ' + loc)
s, _, b = req('/team-updates/latest.json', *T)
feed = json.loads(b)
check(s == 200 and feed['version'] == '2.0.0' and feed['sha256'] == sha and feed['file'] == name and feed['required'] is False, 'feed has it')
s, _, b = req('/team-updates/' + name, *T); check(s == 200 and b == data, 'installer downloads with the update code')
check(req('/team-updates/' + name, *U)[0] == 401, 'and not without it')

# Staging (GitHub Actions or the Deck), then Release to students.
name2, data2, sha2 = installer('2.0.1')
check(stage(name2, data2, sha2, user=U)[0] == 403, 'only the release account stages')
check(stage(name2, data2, sha2, user=M)[0] == 403, 'a mentor stages on the page instead')
check(stage(name2, data2, 'cd' * 32)[0] == 400, 'staging checks the SHA-256')
s, _, b = stage(name2, data2, sha2); check(s == 200 and 'Staged 2.0.1' in b, 'staged ' + b)
check(req('/team-updates/staged/' + name2, *T)[0] == 403, 'staged installers are not downloadable')
check(json.loads(req('/team-updates/latest.json', *T)[2])['version'] == '2.0.0', 'staging alone publishes nothing')
check('Release to students' in text('/admin/addin', *M)[2], 'staged build shown')
s, loc = post('/admin/addin', {'action': 'release-staged'}); check('Published CAD Hub 2.0.1' in loc, 'release staged ' + loc)
check(json.loads(req('/team-updates/latest.json', *T)[2])['version'] == '2.0.1', 'feed moved on')
s, loc = post('/admin/addin', {'action': 'release-staged'}); check('Nothing is staged' in loc, 'nothing left to release')
s, _, b = stage(*installer('2.0.2')); check(s == 200, 'stage again')
s, loc = post('/admin/addin', {'action': 'discard-staged'}); check('Discarded staged 2.0.2' in loc, 'discard')
check(json.loads(req('/team-updates/latest.json', *T)[2])['version'] == '2.0.1', 'discard publishes nothing')

# State survives a restart; 1.x keys in state.json are left alone.
subprocess.run(['docker', 'restart', 'joco-test'], check=True, capture_output=True)
for _ in range(60):
    try:
        if req('/')[0] == 200:
            break
    except Exception:
        pass
    __import__('time').sleep(1)
check(json.loads(req('/team-updates/latest.json', *T)[2])['version'] == '2.0.1', 'feed after restart')
check(req('/admin/addin', *M)[0] == 200, 'mentor after restart')
print('PASS: %d update server checks' % n)
