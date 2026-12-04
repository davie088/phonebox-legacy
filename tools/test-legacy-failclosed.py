"""Verify invalid Legacy configuration does not prevent the original local agent starting."""
import json
import os
import pathlib
import socket
import subprocess
import tempfile
import time
import urllib.error
import urllib.request

root = pathlib.Path(__file__).resolve().parent.parent
dotnet = os.environ.get('PHONEBOX_DOTNET', r'C:\Program Files\dotnet\dotnet.exe')
dll = pathlib.Path(os.environ.get('PHONEBOX_AGENT_DLL', str(root / 'agent/PhoneBox.Agent/bin/Debug/net10.0-windows10.0.19041.0/PhoneBoxAgent.dll')))
with socket.socket() as sock:
    sock.bind(('127.0.0.1', 0))
    port = sock.getsockname()[1]
with tempfile.TemporaryDirectory(prefix='phonebox-legacy-failclosed-') as temp:
    config = pathlib.Path(temp) / 'config.json'
    config.write_text(json.dumps({'legacy': {'enabled': True, 'host': '127.0.0.1', 'bindAddress': '127.0.0.1', 'port': 8767, 'certificatePath': str(pathlib.Path(temp) / 'missing.pfx')}, 'updates': {'auto': False}, 'deviceSerial': 'legacy-test-no-device'}), encoding='utf-8')
    agent = subprocess.Popen([dotnet, str(dll), '--config', str(config), '--port', str(port)], cwd=root, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    try:
        base = 'http://127.0.0.1:' + str(port)
        for _ in range(60):
            try:
                with urllib.request.urlopen(base + '/api/legacy/status', timeout=2) as response:
                    status = json.load(response)
                break
            except (OSError, urllib.error.URLError):
                if agent.poll() is not None:
                    raise RuntimeError('agent exited')
                time.sleep(1)
        else:
            raise RuntimeError('agent did not start')
        assert not status['enabled'] and status['error']
        with urllib.request.urlopen(base + '/api/info', timeout=5) as response:
            assert response.status == 200
        print('PASS: invalid Legacy certificate leaves the original local API available')
    finally:
        agent.terminate()
        agent.wait(timeout=30)
    certs = pathlib.Path(temp) / 'certs'
    subprocess.run([dotnet, str(dll), '--legacy-create-cert', '127.0.0.1', str(certs)], check=True)
    with socket.socket() as occupied:
        occupied.bind(('127.0.0.1', 0))
        occupied.listen()
        legacy_port = occupied.getsockname()[1]
        config = pathlib.Path(temp) / 'occupied.json'
        config.write_text(json.dumps({'legacy': {'enabled': True, 'host': '127.0.0.1', 'bindAddress': '127.0.0.1', 'port': legacy_port, 'certificatePath': str(certs / 'legacy-server.pfx')}, 'updates': {'auto': False}, 'deviceSerial': 'legacy-test-no-device'}), encoding='utf-8')
        with socket.socket() as probe:
            probe.bind(('127.0.0.1', 0))
            new_port = probe.getsockname()[1]
        agent = subprocess.Popen([dotnet, str(dll), '--config', str(config), '--port', str(new_port)], cwd=root, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        try:
            base = 'http://127.0.0.1:' + str(new_port)
            for _ in range(60):
                try:
                    with urllib.request.urlopen(base + '/api/legacy/status', timeout=2) as response:
                        status = json.load(response)
                    break
                except (OSError, urllib.error.URLError):
                    if agent.poll() is not None:
                        raise RuntimeError('agent exited on occupied Legacy port')
                    time.sleep(1)
            else:
                raise RuntimeError('agent did not start with occupied Legacy port')
            assert not status['enabled'] and status['error']
            with urllib.request.urlopen(base + '/api/info', timeout=5) as response:
                assert response.status == 200
            print('PASS: occupied Legacy port leaves the original local API available')
        finally:
            agent.terminate()
            agent.wait(timeout=30)
