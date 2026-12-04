"""Temporarily trust an isolated CA for the current user and exercise a real Chromium browser."""
import hashlib
import json
import os
import pathlib
import shutil
import socket
import subprocess
import tempfile
import time
import urllib.error
import urllib.request

ROOT = pathlib.Path(__file__).resolve().parent.parent
DOTNET = os.environ.get('PHONEBOX_DOTNET', r'C:\Program Files\dotnet\dotnet.exe')
DLL = pathlib.Path(os.environ.get('PHONEBOX_AGENT_DLL', str(ROOT / 'agent/PhoneBox.Agent/bin/Debug/net10.0-windows10.0.19041.0/PhoneBoxAgent.dll')))
NODE = os.environ.get('PHONEBOX_NODE') or shutil.which('node') or 'node'
MODULES = os.environ.get('NODE_PATH', str(ROOT / 'tools/ui-tests/node_modules'))
CHROME = os.environ.get('PHONEBOX_CHROME', r'C:\Program Files\Google\Chrome\Application\chrome.exe')

def port():
    with socket.socket() as sock:
        sock.bind(('127.0.0.1', 0))
        return sock.getsockname()[1]

with tempfile.TemporaryDirectory(prefix='phonebox-legacy-browser-') as tmp:
    root = pathlib.Path(tmp)
    certs = root / 'certs'
    subprocess.run([DOTNET, str(DLL), '--legacy-create-cert', '127.0.0.1', str(certs)], check=True)
    fingerprint = hashlib.sha1((certs / 'legacy-ca.cer').read_bytes()).hexdigest()
    local, legacy = port(), port()
    config = root / 'config.json'
    config.write_text(json.dumps({'legacy': {'enabled': True, 'host': '127.0.0.1', 'bindAddress': '127.0.0.1', 'port': legacy, 'certificatePath': str(certs / 'legacy-server.pfx')}, 'updates': {'auto': False}, 'deviceSerial': 'legacy-test-no-device'}), encoding='utf-8')
    installed = False
    isolated_proxy = os.environ.get('PHONEBOX_BROWSER_TLS_PROXY') == '1'
    agent = None
    try:
        if not isolated_proxy:
            subprocess.run(['certutil', '-user', '-f', '-addstore', 'Root', str(certs / 'legacy-ca.cer')], check=True, stdout=subprocess.DEVNULL)
            installed = True
        agent = subprocess.Popen([DOTNET, str(DLL), '--config', str(config), '--port', str(local)], cwd=ROOT, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        admin, base = 'http://127.0.0.1:' + str(local), 'https://127.0.0.1:' + str(legacy)
        for _ in range(60):
            try:
                with urllib.request.urlopen(admin + '/api/legacy/status', timeout=2) as response:
                    assert json.load(response)['enabled']
                break
            except (OSError, urllib.error.URLError):
                if agent.poll() is not None:
                    raise RuntimeError('agent exited')
                time.sleep(1)
        else:
            raise RuntimeError('agent did not become ready')
        env = os.environ.copy()
        env['NODE_PATH'] = MODULES
        if isolated_proxy:
            env['PHONEBOX_BROWSER_CA_FILE'] = str(certs / 'legacy-ca.cer')
        output = os.environ.get('PHONEBOX_LEGACY_EVIDENCE_DIR', str(ROOT / 'docs/legacy/evidence'))
        subprocess.run([NODE, str(ROOT / 'tools/legacy-browser-check.js'), base, admin, output, CHROME], cwd=ROOT, env=env, check=True)
    finally:
        try:
            if agent is not None:
                agent.terminate()
                agent.wait(timeout=30)
        finally:
            if installed:
                subprocess.run(['certutil', '-user', '-delstore', 'Root', fingerprint], check=True, stdout=subprocess.DEVNULL)
                print('Temporary test CA removed from CurrentUser Root')
