// RetroMeter. Creator: Sina Jahanbakhsh
// The controls. Talks to WebWindow.cs: it sends {t:"init"|"choices"|"live"|"auto"}, this sends {t:...} back.
'use strict';
{
  const $ = s => document.getElementById(s), all = s => [...document.querySelectorAll(s)];
  const host = window.chrome && chrome.webview;
  const send = (t, o) => { if (host) host.postMessage({ t, ...o }); };

  const EFFECTS = [                               // name in Settings.cs, label, note, number in the firmware
    ['Load', 'PC load', 'Gets brighter when the CPU or GPU is busy.', 0],
    ['Steady', 'Steady', 'Always at the brightness you set.', 0],
    ['Temperature', 'Temperature', 'Dim when the PC is cool, bright when it is hot.', 0],
    ['Breathing', 'Breathing', 'Slowly fades in and out.', 1],
    ['Pulse', 'Activity', 'Breathes, and speeds up when the PC is busy.', 5],
    ['Heartbeat', 'Heartbeat', 'Two quick beats, then a pause.', 2],
    ['Candle', 'Candle', 'Flickers softly like a flame.', 3],
    ['Blink', 'Slow blink', 'Switches on and off.', 4],
    ['Off', 'Off', 'The four LEDs stay dark.', 0],
  ];
  let S = null, live = null, page = 0, choices = [], boxPage = -1, night = false;

  // ---------- build ----------
  $('effects').append(...EFFECTS.map(([id, label]) => {
    const b = document.createElement('button');
    b.className = 'plate'; b.setAttribute('role', 'radio'); b.dataset.effect = id; b.textContent = label;
    b.onclick = () => { S.effect = id; send('effect', { v: id }); show(); };
    return b;
  }));
  const slots = [];
  ['Line 1', 'Line 2'].forEach((name, l) => {
    const line = document.createElement('div'); line.className = 'line';
    const h = document.createElement('b'); h.textContent = name; line.append(h);
    ['left', 'right'].forEach((side, c) => {
      const i = l * 2 + c, d = document.createElement('div'), sel = document.createElement('select'), inp = document.createElement('input');
      d.className = 'slot'; sel.id = 'sel' + i; inp.id = 'lab' + i;
      sel.setAttribute('aria-label', `${name}, ${side}: value`); inp.setAttribute('aria-label', `${name}, ${side}: label`);
      inp.maxLength = 12; inp.placeholder = 'Automatic label'; inp.spellcheck = false;
      sel.onchange = () => { S.pages[page][i] = { m: sel.value, l: '' }; inp.value = ''; slot(i); };
      inp.oninput = () => { S.pages[page][i].l = inp.value; slot(i); };
      d.append(sel, inp); line.append(d); slots.push({ sel, inp });
    });
    $('slots').append(line);
  });
  const slot = i => send('slot', { page, i, m: S.pages[page][i].m, l: S.pages[page][i].l });

  // ---------- show ----------
  function options() {
    const groups = new Map();
    for (const c of choices) { if (!groups.has(c.g)) groups.set(c.g, []); groups.get(c.g).push(c); }
    for (const { sel } of slots) sel.replaceChildren(...[...groups].map(([g, list]) => {
      const o = document.createElement('optgroup'); o.label = g;
      o.append(...list.map(c => new Option(c.n, c.id))); return o;
    }));
  }
  function showPage() {
    all('[data-page]').forEach(b => b.setAttribute('aria-checked', +b.dataset.page === page));
    slots.forEach(({ sel, inp }, i) => {
      const s = S.pages[page][i];
      [...sel.querySelectorAll('.lost')].forEach(o => o.remove());
      sel.value = s.m;
      if (sel.selectedIndex < 0) { const o = new Option('Sensor not found', s.m); o.className = 'lost'; sel.append(o); sel.value = s.m; }
      if (document.activeElement !== inp) inp.value = s.l;
    });
    Stage.page([0, -1, 1][page]); note(); lcd();
  }
  function note() {
    $('pageNote').textContent = boxPage < 0 ? 'The switch on the box picks one of these pages.'
      : boxPage === page ? 'This page is on your LCD now.' : 'Move the switch on the box to see this page.';
  }
  const lcd = () => { if (live) Stage.lcd(live.lines[page], S.lcd); };
  function show() {
    const e = EFFECTS.find(x => x[0] === S.effect);
    all('[data-effect]').forEach(b => b.setAttribute('aria-checked', b.dataset.effect === S.effect));
    $('effectNote').textContent = e[2]; $('speed').disabled = !e[3];
    $('oBright').textContent = S.bright + '%'; $('oSpeed').textContent = S.speed;
    $('bright').value = S.bright; $('speed').value = S.speed;
    $('lcdLight').checked = S.lcd; $('tray').checked = S.tray;
    light(); lcd();
  }
  const light = () => Stage.light(EFFECTS.find(x => x[0] === S.effect)[3], S.speed, (live ? live.light : 0) / 255, S.bright / 100);

  // ---------- controls ----------
  function setPage(p) { page = p; showPage(); }
  all('[data-page]').forEach(b => b.onclick = () => setPage(+b.dataset.page));
  all('[role=radiogroup]').forEach(g => g.onkeydown = e => {            // arrow keys move inside a group
    const d = { ArrowRight: 1, ArrowDown: 1, ArrowLeft: -1, ArrowUp: -1 }[e.key]; if (!d) return;
    const b = [...g.querySelectorAll('button:not(:disabled)')], n = b[(b.indexOf(document.activeElement) + d + b.length) % b.length];
    e.preventDefault(); n.focus(); n.click();
  });
  $('reset').onclick = () => send('reset', { page });
  $('lcdLight').onchange = e => { S.lcd = e.target.checked; send('lcd', { v: S.lcd }); lcd(); };
  $('bright').oninput = e => { S.bright = +e.target.value; send('bright', { v: S.bright }); show(); };
  $('speed').oninput = e => { S.speed = +e.target.value; send('speed', { v: S.speed }); show(); };
  $('tray').onchange = e => send('tray', { v: e.target.checked });
  $('auto').onchange = e => { e.target.disabled = true; send('auto', { v: e.target.checked }); };
  all('[data-view]').forEach(b => b.onclick = () => Stage.go(b.dataset.view));
  function setNight(on) {
    night = on; Stage.night(on); document.body.classList.toggle('dark', on);
    $('night').setAttribute('aria-pressed', on);
  }
  $('night').onclick = () => { setNight(!night); send('night', { v: night }); };

  Stage.on('click', id => {
    if (id === 'switch') setPage([1, 2, 0][page]);                       // centre, left, right, centre
    else if (id === 'lcd') { $('secLcd').scrollIntoView({ block: 'nearest', behavior: 'smooth' }); slots[0].sel.focus(); }
    else { $('secLight').scrollIntoView({ block: 'nearest', behavior: 'smooth' }); document.querySelector('[data-effect][aria-checked=true]').focus(); }
  });
  Stage.on('ready', () => { $('wait').hidden = true; send('ready'); });
  Stage.on('fail', m => { $('wait').textContent = 'The 3D model could not be shown. The controls still work.'; send('error', { v: m }); });

  // ---------- messages from the app ----------
  const got = {
    init(m) { S = m.settings; choices = m.choices; options(); $('about').textContent = m.about; setNight(S.night); show(); showPage(); },
    choices(m) {
      choices = m.choices;
      const a = document.activeElement;                                  // don't close a list that is open
      if (a.tagName === 'SELECT') a.addEventListener('blur', () => { options(); showPage(); }, { once: true });
      else { options(); showPage(); }
    },
    page(m) { S.pages[m.page] = m.slots; showPage(); },
    auto(m) { $('auto').checked = m.v; $('auto').disabled = !m.can; },
    live(m) {
      live = m; if (!S) return;
      for (const [id, x] of [['rCpu', m.cpu], ['rGpu', m.gpu], ['rRam', m.ram]]) $(id).textContent = Math.round(x) + '%';
      Stage.values(m.cpu, m.gpu, m.ram, m.disk / 1000); Stage.power(m.on); light();
      $('status').className = m.on ? 'on' : '';
      $('status').lastElementChild.textContent = m.status;
      $('notice').hidden = !m.notice; $('notice').textContent = m.notice;
      const old = m.on && m.old;                                         // this board can't run the moving effects
      all('[data-effect]').forEach(b => { b.disabled = old && EFFECTS.find(x => x[0] === b.dataset.effect)[3] > 0; });
      if (m.page !== boxPage) { boxPage = m.page; if (boxPage >= 0) setPage(boxPage); else note(); }
      lcd();
    },
  };
  if (host) { host.addEventListener('message', e => got[e.data.t](e.data)); send('hello'); }
  else {                                                                 // opened as a plain page: sample data
    const s = (m, l = '') => ({ m, l }), q = new URLSearchParams(location.search);
    const c = [['', '(empty)'], ['cpu_temp', 'CPU temperature'], ['gpu_temp', 'GPU temperature'], ['nvme_temp', 'SSD temperature'], ['net_down', 'Download speed'], ['net_up', 'Upload speed'], ['net_rx_total', 'Downloaded since start-up'], ['net_tx_total', 'Uploaded since start-up'], ['cpu_power', 'CPU power'], ['gpu_power', 'GPU power'], ['cpu_clock', 'CPU clock (average)'], ['gpu_clock', 'GPU clock']].map(([id, n]) => ({ id, n, g: 'Common' }));
    got.init({ settings: { pages: [[s('cpu_temp'), s('gpu_temp'), s('nvme_temp'), s('')], [s('net_down'), s('net_up'), s('net_rx_total'), s('net_tx_total')], [s('cpu_power'), s('gpu_power'), s('cpu_clock'), s('gpu_clock')]], effect: q.get('effect') || 'Steady', bright: 80, speed: 5, lcd: true, tray: true, night: q.has('night') }, choices: c, about: 'Sample data.' });
    const lines = [['CPU 48\u00B0  GPU 51\u00B0', 'SSD temp    39\u00B0C'], ['\u219312.3Mb  \u2191 850Kb', '\u2193 5.2GB  \u2191 468MB'], ['CPU 65W  GPU 21W', 'CPU4.8G  GPU2.1G']];
    const tick = () => got.live({ cpu: 37, gpu: 62, ram: 66, disk: q.has('disk') ? 1000 : 0, light: 255, lines, on: true, old: false, status: 'Connected on COM6, firmware 1.6', notice: '', page: 1 });
    tick(); setInterval(tick, 200);
    if (q.get('view')) Stage.on('ready', () => { $('wait').hidden = true; Stage.go(q.get('view'), 0); });
  }
}
