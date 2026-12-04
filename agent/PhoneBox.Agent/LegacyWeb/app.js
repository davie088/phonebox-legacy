(function () {
  'use strict';
  var status = document.getElementById('status'), form = document.getElementById('pair'), dashboard = document.getElementById('dashboard');
  var timer = null, delay = 4000, pending = false, refresh = false, generation = 0, busy = false;
  var pairButton = form.querySelector('button'), logoutButton = document.getElementById('logout');
  function request(path, options) {
    options = options || {};
    return new Promise(function (resolve, reject) {
      var xhr = new XMLHttpRequest();
      xhr.open(options.method || 'GET', path, true);
      xhr.timeout = 8000;
      var headers = options.headers || {};
      Object.keys(headers).forEach(function (name) { xhr.setRequestHeader(name, headers[name]); });
      xhr.onload = function () { resolve({ status: xhr.status, ok: xhr.status >= 200 && xhr.status < 300, json: function () { return JSON.parse(xhr.responseText); } }); };
      xhr.onerror = xhr.ontimeout = function () { reject(new Error('network')); };
      xhr.send(options.body || null);
    });
  }
  function schedule() { clearTimeout(timer); timer = setTimeout(update, delay); }
  function update() {
    if (pending) { refresh = true; return; }
    if (document.hidden) { schedule(); return; }
    pending = true;
    var current = generation;
    request('/legacy/api/v1/state').then(function (r) {
      if (current !== generation) return null;
      if (r.status === 401) { form.hidden = false; dashboard.hidden = true; status.textContent = 'Pair this browser to continue.'; delay = 4000; return null; }
      if (!r.ok) throw new Error('offline');
      return r.json();
    }).then(function (s) {
      if (!s || current !== generation) return;
      form.hidden = true; dashboard.hidden = false; status.textContent = 'Connected'; delay = 4000;
      document.getElementById('machine').textContent = s.machine;
      document.getElementById('system').textContent = s.os;
      document.getElementById('cpu').textContent = s.cpuPercent == null ? '—' : s.cpuPercent + '%';
      document.getElementById('ram').textContent = s.ramPercent == null ? '—' : s.ramPercent + '%';
      document.getElementById('memory').textContent = s.ramTotalGiB == null ? 'Unavailable' : s.ramUsedGiB + ' / ' + s.ramTotalGiB + ' GiB';
      document.getElementById('updated').textContent = s.capturedAt ? 'Sample: ' + new Date(s.capturedAt).toLocaleTimeString() : 'Waiting for first sample';
    }).catch(function () { if (current === generation) { status.textContent = 'Connection lost. Retrying…'; delay = Math.min(delay * 2, 30000); } }).then(function () { pending = false; if (refresh) { refresh = false; update(); } else schedule(); });
  }
  function post(path, body) { return request(path, { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-PhoneBox-Legacy': '1' }, body: JSON.stringify(body), cache: 'no-store' }); }
  function changeSession(path, body, error) {
    if (busy) return;
    busy = true; pairButton.disabled = logoutButton.disabled = true; generation++;
    post(path, body).then(function (r) { if (!r.ok) throw new Error('request'); document.getElementById('code').value = ''; update(); }).catch(function () { status.textContent = error; }).then(function () { busy = false; pairButton.disabled = logoutButton.disabled = false; });
  }
  form.addEventListener('submit', function (e) { e.preventDefault(); changeSession('/legacy/pair', { code: document.getElementById('code').value.trim() }, 'Pairing failed. Check the code and try again.'); });
  logoutButton.addEventListener('click', function () { changeSession('/legacy/api/v1/session/revoke', {}, 'Could not sign out. Retry when connected.'); });
  document.addEventListener('visibilitychange', function () { if (!document.hidden) { delay = 4000; clearTimeout(timer); update(); } });
  update();
}());
