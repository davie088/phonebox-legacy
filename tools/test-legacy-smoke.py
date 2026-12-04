"""Run an isolated agent and exercise Legacy HTTPS with a trusted test CA."""
import http.cookiejar
import http.client
import json
import os
import pathlib
import socket
import ssl
import subprocess
import tempfile
import time
import urllib.error
import urllib.request

ROOT = pathlib.Path(__file__).resolve().parent.parent
DOTNET = os.environ.get('PHONEBOX_DOTNET', r'C:\Program Files\dotnet\dotnet.exe')
DLL = pathlib.Path(os.environ.get('PHONEBOX_AGENT_DLL', str(ROOT / 'agent/PhoneBox.Agent/bin/Debug/net10.0-windows10.0.19041.0/PhoneBoxAgent.dll')))

def free_port():
    with socket.socket() as sock:
        sock.bind(('127.0.0.1', 0))
        return sock.getsockname()[1]

with tempfile.TemporaryDirectory(prefix='phonebox-legacy-smoke-') as temp:
    path = pathlib.Path(temp)
    certs = path / 'certs'
    subprocess.run([DOTNET, str(DLL), '--legacy-create-cert', '127.0.0.1', str(certs)], check=True)
    local, legacy = free_port(), free_port()
    config = path / 'config.json'
    config.write_text(json.dumps({'legacy': {'enabled': True, 'host': '127.0.0.1', 'bindAddress': '127.0.0.1', 'port': legacy, 'certificatePath': str(certs / 'legacy-server.pfx')}, 'updates': {'auto': False}, 'deviceSerial': 'legacy-test-no-device'}), encoding='utf-8')
    agent = subprocess.Popen([DOTNET, str(DLL), '--config', str(config), '--port', str(local)], cwd=ROOT, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    try:
        admin = 'http://127.0.0.1:' + str(local)
        base = 'https://127.0.0.1:' + str(legacy)
        pem = ssl.DER_cert_to_PEM_cert((certs / 'legacy-ca.cer').read_bytes())
        context = ssl.create_default_context(cadata=pem)
        jar = http.cookiejar.CookieJar()
        opener = urllib.request.build_opener(urllib.request.HTTPSHandler(context=context), urllib.request.HTTPCookieProcessor(jar))
        for attempt in range(60):
            try:
                with urllib.request.urlopen(admin + '/api/legacy/status', timeout=2) as response:
                    status = json.load(response)
                break
            except (OSError, urllib.error.URLError):
                if agent.poll() is not None:
                    raise RuntimeError('agent exited before becoming ready')
                time.sleep(1)
        else:
            raise RuntimeError('agent did not become ready')
        assert status['enabled'] and status['url'] == base + '/legacy/'
        try:
            urllib.request.urlopen(urllib.request.Request(admin + '/api/legacy/pair/start', data=b'', method='POST'))
            raise AssertionError('administrative POST without header accepted')
        except urllib.error.HTTPError as error:
            assert error.code == 403
        with urllib.request.urlopen(urllib.request.Request(admin + '/api/legacy/pair/start', data=b'', headers={'X-PhoneBox-Legacy-Admin': '1'}, method='POST')) as response:
            code = json.load(response)['code']
        headers = {'Origin': base, 'X-PhoneBox-Legacy': '1', 'Content-Type': 'application/json'}
        def post(url, body):
            return opener.open(urllib.request.Request(url, data=json.dumps(body).encode(), headers=headers, method='POST'))
        with post(base + '/legacy/pair', {'code': code}) as response:
            assert response.status == 200
        with opener.open(base + '/legacy/') as response:
            assert b'PhoneBox Legacy' in response.read()
        for attempt in range(15):
            with opener.open(base + '/legacy/api/v1/state') as response:
                state = json.load(response)
            if state['capturedAt'] and state['ramTotalGiB']:
                break
            time.sleep(1)
        assert state['capturedAt'] and state['ramTotalGiB'] > 0
        cookie = '; '.join(item.name + '=' + item.value for item in jar)
        assert cookie
        for target in ['/api/settings', '/API/settings', '//api/settings', '/legacy/../api/settings', '/legacy/%2e%2e/api/settings', '/legacy/%2F..%2Fapi/settings']:
            conn = http.client.HTTPSConnection('127.0.0.1', legacy, context=context, timeout=5)
            conn.request('GET', target, headers={'Cookie': cookie})
            response = conn.getresponse()
            assert response.status in (400, 401, 403, 404, 405), (target, response.status)
            response.read()
            conn.close()
        try:
            opener.open(base + '/api/settings')
            raise AssertionError('privileged endpoint was reachable')
        except urllib.error.HTTPError as error:
            assert error.code in (401, 404)
        with post(base + '/legacy/api/v1/session/revoke', {}) as response:
            assert response.status == 200
        try:
            opener.open(base + '/legacy/api/v1/state')
            raise AssertionError('revoked session was accepted')
        except urllib.error.HTTPError as error:
            assert error.code == 401
        with urllib.request.urlopen(urllib.request.Request(admin + '/api/legacy/pair/start', data=b'', headers={'X-PhoneBox-Legacy-Admin': '1'}, method='POST')) as response:
            code = json.load(response)['code']
        with post(base + '/legacy/pair', {'code': code}) as response:
            assert response.status == 200
        with urllib.request.urlopen(admin + '/api/legacy/sessions') as response:
            sessions = json.load(response)
        assert len(sessions) == 1 and 'id' in sessions[0]
        with urllib.request.urlopen(urllib.request.Request(admin + '/api/legacy/sessions/' + sessions[0]['id'] + '/revoke', data=b'', headers={'X-PhoneBox-Legacy-Admin': '1'}, method='POST')) as response:
            assert response.status == 200
        try:
            opener.open(base + '/legacy/api/v1/state')
            raise AssertionError('administratively revoked session was accepted')
        except urllib.error.HTTPError as error:
            assert error.code == 401
        print('PASS: trusted HTTPS, pairing, page, real metrics, isolation and revocation')
    finally:
        agent.terminate()
        agent.wait(timeout=30)
