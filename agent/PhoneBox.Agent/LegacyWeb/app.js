(function () {
  'use strict';
  var status = document.getElementById('status'), form = document.getElementById('pair'), dashboard = document.getElementById('dashboard');
  var timer = null, delay = 4000, pending = false, refresh = false, generation = 0, busy = false;
  var pairButton = form.querySelector('button'), logoutButton = document.getElementById('logout');
  var lastSample = null, lastSnapshot = null, selectedView = 'overview', isConnected = false;
  function text(id, value) { var el = document.getElementById(id); if (el.textContent !== value) el.textContent = value; }
  function history(id, relative) {
    var root = document.getElementById(id), bars = [], values = [], i;
    for (i = 0; i < 24; i++) { var bar = document.createElement('span'); bar.hidden = true; root.appendChild(bar); bars.push(bar); }
    var add = function (value) {
      if (typeof value !== 'number' || !isFinite(value)) return;
      values.push(Math.max(0, relative ? value : Math.min(100, value))); if (values.length > bars.length) values.shift();
      var peak = relative ? Math.max.apply(null, values) : 100;
      for (var j = 0; j < bars.length; j++) { bars[j].hidden = j >= values.length; if (j < values.length) bars[j].style.height = Math.max(2, peak ? 100 * values[j] / peak : 0) + '%'; }
    };
    add.clear = function () { values = []; for (var k = 0; k < bars.length; k++) bars[k].hidden = true; };
    return add;
  }
  var cpuHistory = history('cpu-history'), ramHistory = history('ram-history'), networkHistory = history('network-history', true);
  function connection(message, online) { isConnected = online; status.textContent = message; status.parentNode.classList.toggle('disconnected', !online); if (!online) text('host-connection', 'Offline'); }
  function measurement(value, unit) { return typeof value === 'number' && isFinite(value) ? value + unit : '—'; }
  function rate(value) {
    if (typeof value !== 'number' || !isFinite(value) || value < 0) return '—';
    if (value >= 1048576) return (value / 1048576).toFixed(1) + ' MiB/s';
    if (value >= 1024) return (value / 1024).toFixed(1) + ' KiB/s';
    return value.toFixed(0) + ' B/s';
  }
  function aiProvider(s, id) {
    if (!s.ai || !s.ai.providers) return null;
    for (var i = 0; i < s.ai.providers.length; i++) if (s.ai.providers[i].id === id) return s.ai.providers[i];
    return null;
  }
  function updateAi(s, id) { var p = aiProvider(s, id); text(id + '-count', p ? measurement(p.recentSessions, '') : '—'); text(id + '-busy', p ? measurement(p.reportedBusy, '') : '—'); text(id + '-waiting', p ? measurement(p.reportedWaiting, '') : '—'); }
  var diskRoot = document.getElementById('disk-list'), diskEmpty = diskRoot.firstElementChild, diskRows = [];
  for (var d = 0; d < 26; d++) { var row = document.createElement('div'), label = document.createElement('span'), value = document.createElement('strong'); row.className = 'host-meta'; label.textContent = 'Volume ' + (d + 1); row.appendChild(label); row.appendChild(value); row.hidden = true; diskRoot.appendChild(row); diskRows.push({ row: row, value: value }); }
  // Metadata and lifecycle mirror the upstream widget registry while keeping an ES5-only client.
  var widgets = [
    { id: 'cpu', name: 'CPU usage', description: 'Total processor load', category: 'system', source: 'state', size: 'half', enabled: true, views: ['overview', 'system'], update: function (s, fresh) {
      var v = s.cpuPercent; text('cpu', v == null ? '—' : v + '%'); text('cpu-model', s.cpuModel || 'Model unavailable'); text('cpu-temp', s.cpuTemperatureC == null ? 'Temperature unavailable' : s.cpuTemperatureC + ' °C · sensor time unavailable'); document.getElementById('cpu-bar').style.width = v == null ? '0%' : Math.max(0, Math.min(100, v)) + '%'; if (fresh) cpuHistory(v);
    } },
    { id: 'memory', name: 'RAM usage', description: 'System memory in use', category: 'system', source: 'state', size: 'half', enabled: true, views: ['overview', 'system'], update: function (s, fresh) {
      var v = s.ramPercent; text('ram', v == null ? '—' : v + '%'); text('memory', s.ramTotalGiB == null ? 'Unavailable' : s.ramUsedGiB + ' / ' + s.ramTotalGiB + ' GiB'); text('ram-available', s.ramAvailableGiB == null ? 'Available memory unavailable' : s.ramAvailableGiB + ' GiB available (rounded)'); document.getElementById('ram-bar').style.width = v == null ? '0%' : Math.max(0, Math.min(100, v)) + '%'; if (fresh) ramHistory(v);
    } },
    { id: 'host', name: 'Your computer', description: 'Host and operating system', category: 'system', source: 'state', size: 'half', enabled: true, views: ['overview', 'system'], update: function (s) { text('machine', s.machine || 'Unavailable'); text('system', s.os || 'Unavailable'); text('host-connection', 'Connected'); text('host-uptime', typeof s.uptimeSeconds === 'number' ? Math.floor(s.uptimeSeconds / 3600) + ' h ' + Math.floor(s.uptimeSeconds % 3600 / 60) + ' m' : '—'); } },
    { id: 'health', name: 'At a glance', description: 'Connection and refresh information', category: 'session', source: 'local', size: 'half', enabled: true, views: ['overview'], update: function () {} },
    { id: 'gpu', name: 'GPU', description: 'First reported graphics processor', category: 'system', source: 'state', size: 'half', enabled: true, views: ['system'], update: function (s) {
      var g = s.gpus && s.gpus.length ? s.gpus[0] : null;
      text('gpu-name', g && g.model ? g.model : 'GPU data unavailable'); text('gpu-util', g ? measurement(g.utilizationPercent, '%') : '—'); text('gpu-temp', g ? measurement(g.temperatureC, ' °C') : '—'); text('gpu-memory', g && typeof g.vramUsedGiB === 'number' && typeof g.vramTotalGiB === 'number' ? g.vramUsedGiB.toFixed(2) + ' / ' + g.vramTotalGiB.toFixed(2) + ' GiB' : '—'); text('gpu-clock-power', g ? measurement(g.clockMHz, ' MHz') + ' / ' + measurement(g.powerW, ' W') : '—');
    } },
    { id: 'network', name: 'Network traffic', description: 'Last reported transfer rates', category: 'system', source: 'state', size: 'half', enabled: true, views: ['system'], update: function (s, fresh) { text('network-down', rate(s.networkDownBytesPerSecond)); text('network-up', rate(s.networkUpBytesPerSecond)); document.getElementById('network-history').hidden = s.networkDownBytesPerSecond == null; if (fresh) networkHistory(s.networkDownBytesPerSecond); } },
    { id: 'storage', name: 'Storage volumes', description: 'Reported fixed-volume capacity', category: 'system', source: 'state', size: 'half', enabled: true, views: ['system'], update: function (s) {
      var disks = s.disks || [], count = Math.min(disks.length, diskRows.length); diskEmpty.hidden = count > 0; if (!count) diskEmpty.textContent = 'Volume data unavailable';
      for (var i = 0; i < diskRows.length; i++) { var item = diskRows[i], hidden = i >= count; if (item.row.hidden !== hidden) item.row.hidden = hidden; if (!hidden) { var value = measurement(disks[i].usedGiB, ' GiB') + ' / ' + measurement(disks[i].totalGiB, ' GiB') + ' · ' + measurement(disks[i].availableGiB, ' GiB') + ' free'; if (item.value.textContent !== value) item.value.textContent = value; } }
    } },
    { id: 'codex', name: 'Codex sessions', description: 'Recent sessions observed by the agent', category: 'ai', source: 'state', size: 'half', enabled: true, views: ['ai'], update: function (s) { updateAi(s, 'codex'); } },
    { id: 'claude', name: 'Claude Code sessions', description: 'Recent sessions observed by the agent', category: 'ai', source: 'state', size: 'half', enabled: true, views: ['ai'], update: function (s) { updateAi(s, 'claude'); } }
  ];
  function available(w, s) {
    if (w.id === 'cpu') return s.cpuPercent != null;
    if (w.id === 'memory') return s.ramTotalGiB != null;
    if (w.id === 'gpu') return !!(s.gpus && s.gpus.length);
    if (w.id === 'network') return s.networkDownBytesPerSecond != null || s.networkUpBytesPerSecond != null;
    if (w.id === 'storage') return !!(s.disks && s.disks.length);
    if (w.category === 'ai') return !!aiProvider(s, w.id);
    return true;
  }
  function updateWidget(w, s, fresh) {
    var box = document.querySelector('[data-widget="' + w.id + '"]');
    try {
      w.available = available(w, s); w.state = w.category === 'ai' && w.available ? 'unverified' : w.available ? 'available' : 'unavailable';
      w.error = null; w.update(s, fresh); w.lastUpdated = s.capturedAt || null;
    } catch (_) { w.state = 'error'; w.error = 'Unable to render widget'; }
    box.setAttribute('data-widget-state', w.state);
  }
  try { var savedWidgets = JSON.parse(localStorage.getItem('legacy-widgets') || '{}'); for (var z = 0; z < widgets.length; z++) if (typeof savedWidgets[widgets[z].id] === 'boolean') widgets[z].enabled = savedWidgets[widgets[z].id]; } catch (_) {}
  function renderView(view) {
    selectedView = view;
    var buttons = document.querySelectorAll('[data-view]');
    for (var i = 0; i < buttons.length; i++) { var active = buttons[i].getAttribute('data-view') === view; buttons[i].classList.toggle('active', active); if (active) buttons[i].setAttribute('aria-current', 'page'); else buttons[i].removeAttribute('aria-current'); }
    for (var j = 0; j < widgets.length; j++) { var w = widgets[j], el = document.querySelector('[data-widget="' + w.id + '"]'); el.hidden = !w.enabled || w.views.indexOf(view) < 0; }
    if (lastSnapshot) for (var k = 0; k < widgets.length; k++) if (widgets[k].enabled && widgets[k].views.indexOf(view) >= 0) updateWidget(widgets[k], lastSnapshot, false);
    if (!isConnected) text('host-connection', 'Offline');
    document.getElementById('dashboard-grid').hidden = view === 'widgets'; document.getElementById('widget-settings').hidden = view !== 'widgets';
    text('view-label', view === 'system' ? 'SYSTEM' : view === 'ai' ? 'AI AGENTS' : view === 'widgets' ? 'WIDGETS' : 'OVERVIEW'); text('page-title', view === 'system' ? 'System monitor' : view === 'ai' ? 'AI agents' : view === 'widgets' ? 'Your widgets' : 'Good to see you.'); text('page-subtitle', view === 'system' ? 'Readings from your computer.' : view === 'ai' ? 'Read-only observed records · source update time unavailable.' : view === 'widgets' ? 'Make this dashboard work for you.' : 'A clear view of your computer, right here.');
    if (view === 'ai' && !dashboard.hidden) update();
  }
  var nav = document.querySelectorAll('[data-view]');
  for (var n = 0; n < nav.length; n++) nav[n].addEventListener('click', function () { renderView(this.getAttribute('data-view')); });
  var options = document.querySelectorAll('[data-widget-option]');
  for (var q = 0; q < options.length; q++) {
    for (var t = 0; t < widgets.length; t++) if (widgets[t].id === options[q].getAttribute('data-widget-option')) options[q].checked = widgets[t].enabled;
    options[q].addEventListener('change', function () {
      var saved = {};
      for (var j = 0; j < widgets.length; j++) { if (widgets[j].id === this.getAttribute('data-widget-option')) widgets[j].enabled = this.checked; saved[widgets[j].id] = widgets[j].enabled; }
      try { localStorage.setItem('legacy-widgets', JSON.stringify(saved)); } catch (_) {}
    });
  }
  var themeButton = document.getElementById('theme');
  function setTheme(light) { document.body.classList.toggle('light', light); themeButton.setAttribute('aria-label', light ? 'Switch to dark theme' : 'Switch to light theme'); try { localStorage.setItem('legacy-theme', light ? 'light' : 'dark'); } catch (_) {} }
  try { setTheme(localStorage.getItem('legacy-theme') === 'light'); } catch (_) { setTheme(false); }
  themeButton.addEventListener('click', function () { setTheme(!document.body.classList.contains('light')); });
  renderView(selectedView);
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
    request('/legacy/api/v1/state' + (selectedView === 'ai' ? '?includeAi=1' : '')).then(function (r) {
      if (current !== generation) return null;
      if (r.status === 401) { form.hidden = false; dashboard.hidden = true; connection('Pair this browser to continue.', false); cpuHistory.clear(); ramHistory.clear(); networkHistory.clear(); lastSample = null; lastSnapshot = null; delay = 4000; return null; }
      if (!r.ok) throw new Error('offline');
      return r.json();
    }).then(function (s) {
      if (!s || current !== generation) return;
      form.hidden = true; dashboard.hidden = false; connection('Connected', true); delay = 4000;
      var fresh = !!s.capturedAt && s.capturedAt !== lastSample;
      lastSnapshot = s;
      if (fresh) lastSample = s.capturedAt;
      for (var i = 0; i < widgets.length; i++) if (widgets[i].enabled && widgets[i].views.indexOf(selectedView) >= 0) updateWidget(widgets[i], s, fresh);
      text('updated', s.capturedAt ? 'Sample: ' + new Date(s.capturedAt).toLocaleTimeString() : 'Waiting for first sample');
    }).catch(function () { if (current === generation) { connection('Connection lost. Retrying…', false); if (lastSample) text('updated', 'Offline · last sample ' + new Date(lastSample).toLocaleTimeString()); delay = Math.min(delay * 2, 30000); } }).then(function () { pending = false; if (refresh) { refresh = false; update(); } else schedule(); });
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
