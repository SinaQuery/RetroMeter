// RetroMeter. Creator: Sina Jahanbakhsh
// The live 3D RetroMeter. three.js (its own authors, MIT) puts its classes in window.THREE.
'use strict';
window.Stage = (() => {
  const T = window.THREE, el = document.getElementById('stage');
  const still = matchMedia('(prefers-reduced-motion: reduce)').matches;
  const v = (x, y, z) => new T.Vector3(x, y, z);
  const SRGB = 'srgb', ADD = 2;

  const gl = new T.WebGLRenderer({ antialias: true, alpha: true, powerPreference: 'low-power' });
  gl.setPixelRatio(Math.min(devicePixelRatio || 1, 1.5));
  gl.toneMapping = 7;                      // neutral: keeps the paint colour true
  gl.shadowMap.enabled = true;
  gl.shadowMap.autoUpdate = false;         // nothing that casts a shadow moves
  el.prepend(gl.domElement);

  const scene = new T.Scene(), cam = new T.PerspectiveCamera(26, 1, .02, 5);
  scene.environment = new T.PMREMGenerator(gl).fromScene(new T.RoomEnvironment(), .04).texture;
  const key = new T.DirectionalLight(0xfff1dc, 1);
  key.position.set(-.35, .7, .45); key.castShadow = true;
  key.shadow.mapSize.set(1024, 1024); key.shadow.radius = 5; key.shadow.bias = -.0006; key.shadow.normalBias = .0006;
  Object.assign(key.shadow.camera, { left: -.2, right: .2, top: .2, bottom: -.2, near: .2, far: 1.6 });
  const rim = new T.DirectionalLight(0x7fa8ff, .5); rim.position.set(.5, .35, -.5);
  const spill = new T.PointLight(0xcfe0ff, 0, .5, 2); spill.position.set(0, .07, .12);   // light the meters throw forward
  scene.add(key, rim, spill);

  const box = new T.Group();               // the model has Z up and is in metres
  box.rotation.x = -Math.PI / 2; box.position.set(0, 0, .045); scene.add(box);

  const ctl = new T.OrbitControls(cam, gl.domElement);
  ctl.enablePan = false; ctl.enableDamping = !still; ctl.dampingFactor = .09;
  ctl.minDistance = .22; ctl.maxDistance = 1.1; ctl.maxPolarAngle = 1.5;
  ctl.target.set(0, .036, 0);

  let dirty = true;
  const touch = () => { dirty = true; };
  let moving = 0;
  ctl.addEventListener('change', () => { moving = performance.now() + 300; touch(); });

  // ---------- small drawing helpers ----------
  function canvas(w, h, draw) {
    const c = document.createElement('canvas'); c.width = w; c.height = h;
    draw(c.getContext('2d'), w, h);
    const t = new T.Texture(c); t.colorSpace = SRGB; t.anisotropy = 8; t.needsUpdate = true;
    return t;
  }
  function radial(stops, cx = .5, cy = .5, r = .5) {
    return canvas(256, 256, (g, w, h) => {
      const f = g.createRadialGradient(cx * w, cy * h, 0, cx * w, cy * h, r * w);
      stops.forEach(([o, c]) => f.addColorStop(o, c)); g.fillStyle = f; g.fillRect(0, 0, w, h);
    });
  }
  const glowMat = (map, color) => new T.MeshBasicMaterial({ map, color, transparent: true, opacity: 0, blending: ADD, depthWrite: false, toneMapped: false });
  const plane = (w, h, mat) => new T.Mesh(new T.PlaneGeometry(w, h), mat);

  // ---------- desk: Sina's mat with the hexagons ----------
  const desk = (() => {
    const S = 2048, R = 76, dx = R * Math.sqrt(3), dy = R * 1.5;
    const map = canvas(S, S, g => {
      g.fillStyle = '#151d2b'; g.fillRect(0, 0, S, S);
      g.lineJoin = 'round';
      let n = 7; const rnd = () => (n = (n * 16807) % 2147483647) / 2147483647;
      for (let r = -1; r < 20; r++) for (let c = -1; c < 17; c++) {
        const x = c * dx + (r & 1 ? dx / 2 : 0), y = r * dy, p = [];
        for (let k = 0; k < 6; k++) p.push([x + R * .97 * Math.cos((k + .5) * Math.PI / 3), y + R * .97 * Math.sin((k + .5) * Math.PI / 3)]);
        g.beginPath(); p.forEach((q, i) => i ? g.lineTo(...q) : g.moveTo(...q)); g.closePath();
        g.fillStyle = `rgba(120,150,200,${.015 + .035 * rnd()})`; g.fill();
        g.strokeStyle = '#0a0e16'; g.lineWidth = 4; g.stroke();
        if (x > S * .6 && rnd() < .5 || rnd() < .035) {           // the green lines, mostly on the right
          const i = Math.floor(rnd() * 6), a = p[i], b = p[(i + 1) % 6], d = p[(i + 2) % 6];
          g.beginPath(); g.moveTo(...a); g.lineTo(...b); if (rnd() < .5) g.lineTo(...d);
          g.strokeStyle = '#8fb52a'; g.lineWidth = 5; g.stroke();
        }
      }
      const f = g.createRadialGradient(S / 2, S / 2, S * .14, S / 2, S / 2, S * .5);    // fades into the page
      f.addColorStop(0, 'rgba(0,0,0,0)'); f.addColorStop(1, '#000');
      g.globalCompositeOperation = 'destination-out'; g.fillStyle = f; g.fillRect(0, 0, S, S);
    });
    const m = plane(1.1, 1.1, new T.MeshStandardMaterial({ map, transparent: true, roughness: .88, metalness: 0 }));
    m.rotation.x = -Math.PI / 2; m.position.y = -.0032; m.receiveShadow = true; scene.add(m);
    return m;
  })();
  const pool = plane(.42, .2, glowMat(radial([[0, '#fff'], [.35, '#777'], [1, '#000']]), 0xaecbff));
  pool.rotation.x = -Math.PI / 2; pool.position.set(-.005, -.0028, .115); scene.add(pool);

  // ---------- materials ----------
  const NOISE = `
    varying vec3 vP; varying vec3 vN0;
    float h21(vec2 p){ p=fract(p*vec2(123.34,456.21)); p+=dot(p,p+45.32); return fract(p.x*p.y); }
    float vn(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f);
      return mix(mix(h21(i),h21(i+vec2(1,0)),f.x),mix(h21(i+vec2(0,1)),h21(i+vec2(1,1)),f.x),f.y); }`;
  function textured(opt, body) {            // the model has no texture coordinates, so paint by position
    const m = new T.MeshStandardMaterial(opt);
    m.onBeforeCompile = s => {
      s.vertexShader = s.vertexShader.replace('#include <common>', '#include <common>\nvarying vec3 vP; varying vec3 vN0;')
        .replace('#include <begin_vertex>', '#include <begin_vertex>\nvP=position; vN0=normal;');
      s.fragmentShader = s.fragmentShader.replace('#include <common>', '#include <common>\n' + NOISE)
        .replace('#include <color_fragment>', '#include <color_fragment>\n{' + body + '}');
    };
    m.customProgramCacheKey = () => body;
    return m;
  }
  const mats = {
    wood: textured({ color: 0xa8643c, roughness: .66 }, `
      vec3 a=abs(vN0); vec2 g = a.x>.6 ? vec2(vP.y,vP.z) : vec2(a.z>.6?vP.y:vP.z, vP.x);
      float broad=vn(g*vec2(70.,9.)), fine=vn(g*vec2(1500.,70.)), fleck=smoothstep(.66,.86,vn(g*vec2(1000.,190.)+7.));
      diffuseColor.rgb*=.8+.24*broad+.16*fine; diffuseColor.rgb*=1.-.26*fleck;`),
    paint: textured({ color: 0xc27d07, roughness: .6 }, `
      float b=vn(vec2(vP.x*90.,vP.z*1500.)), c=vn(vP.xz*vec2(35.,45.));
      diffuseColor.rgb*=.93+.09*b+.05*c;`),
    brass: textured({ color: 0xd9b45c, metalness: .85, roughness: .34 }, `
      diffuseColor.rgb*=.86+.24*vn(vec2(vP.x*22.,vP.z*2600.));`),
    steel: new T.MeshStandardMaterial({ color: 0xc9ccd0, metalness: .85, roughness: .32 }),
    black: new T.MeshStandardMaterial({ color: 0x15161a, roughness: .5 }),
    housing: new T.MeshStandardMaterial({ color: 0xaaa69c, roughness: .7, emissive: 0xbfd2ff }),
    dial: new T.MeshStandardMaterial({ color: 0xefe8d8, roughness: .85, emissive: 0xdfe7ff }),
    brand: new T.MeshStandardMaterial({ color: 0xefe6d0, roughness: .8, emissive: 0xffeed2 }),
    ink: new T.MeshStandardMaterial({ color: 0x17161a, roughness: .9 }),
    red: new T.MeshStandardMaterial({ color: 0xc4262e, roughness: .8, emissive: 0xc4262e }),
    needle: new T.MeshStandardMaterial({ color: 0xd3202a, roughness: .5, emissive: 0xd3202a }),
    disk: new T.MeshStandardMaterial({ color: 0xefe6d0, roughness: .8, emissive: 0x2f6bff }),
    pwr: new T.MeshStandardMaterial({ color: 0xefe6d0, roughness: .8, emissive: 0xff2314 }),
    lcd: new T.MeshStandardMaterial({ color: 0x0b1a4a, roughness: .2 }),
  };
  function kind(n) {
    if (/^LCD_text/.test(n)) return null;
    if (/^(Side|Top|Bottom)_board|_block/.test(n)) return 'wood';
    if (/^(Front|Back)_panel/.test(n)) return 'paint';
    if (/^(Meter_ring|Brass|LCD_trim)/.test(n)) return 'brass';
    if (/^(Panel_screw|Toggle|USB-C_nut|USB-C_shell)/.test(n)) return 'steel';
    if (/^Meter_case/.test(n)) return 'housing';
    if (/black_print/.test(n)) return 'ink';
    if (/red_print/.test(n)) return 'red';
    if (/_dial/.test(n)) return 'dial';
    if (/^Brand_label/.test(n)) return 'brand';
    if (/^DISK_label/.test(n)) return 'disk';
    if (/^PWR_label/.test(n)) return 'pwr';
    if (/^LCD_screen/.test(n)) return 'lcd';
    return 'black';
  }
  // Joins many small meshes into one, in the box's own coordinates (208 parts become about 15 draw calls).
  function merge(list) {
    let nv = 0, ni = 0;
    for (const { g } of list) { nv += g.attributes.position.count; ni += g.index.count; }
    const pos = new Float32Array(nv * 3), nor = new Float32Array(nv * 3), idx = new Uint32Array(ni), p = v();
    let a = 0, b = 0;
    for (const { g, m } of list) {
      const P = g.attributes.position, N = g.attributes.normal, I = g.index;
      for (let i = 0; i < P.count; i++) {
        p.fromBufferAttribute(P, i).applyMatrix4(m).toArray(pos, (a + i) * 3);
        p.fromBufferAttribute(N, i).transformDirection(m).toArray(nor, (a + i) * 3);
      }
      for (let i = 0; i < I.count; i++) idx[b + i] = I.getX(i) + a;
      a += P.count; b += I.count;
    }
    const o = new T.BufferGeometry();
    o.setAttribute('position', new T.BufferAttribute(pos, 3));
    o.setAttribute('normal', new T.BufferAttribute(nor, 3));
    o.setIndex(new T.BufferAttribute(idx, 1));
    return o;
  }

  // ---------- LCD: the real 5x8 dots ----------
  const FONT = ('0000000000 00005F0000 0007000700 147F147F14 242A7F2A12 2313086462 3649562050 0008070300 001C224100 0041221C00 2A1C7F1C2A 08083E0808 0080703000 0808080808 0000606000 2010080402 ' +
    '3E5149453E 00427F4000 7249494946 2141494D33 1814127F10 2745454539 3C4A494931 4121110907 3649494936 464949291E 0000140000 0040340000 0008142241 1414141414 0041221408 0201590906 3E415D594E ' +
    '7C1211127C 7F49494936 3E41414122 7F4141413E 7F49494941 7F09090901 3E41415173 7F0808087F 00417F4100 2040413F01 7F08142241 7F40404040 7F021C027F 7F0408107F 3E4141413E 7F09090906 3E4151215E 7F09192946 2649494932 03017F0103 3F4040403F 1F2040201F 3F4038403F 6314081463 0304780403 6159494D43 ' +
    '007F414141 0204081020 004141417F 0402010204 4040404040 0003070800 2054547840 7F28444438 3844444428 384444287F 3854545418 00087E0902 18A4A49C78 7F08040478 00447D4000 2040403D00 7F10284400 00417F4000 7C04780478 7C08040478 3844444438 FC18242418 18242418FC 7C08040408 4854545424 04043F4424 3C4040207C 1C2040201C 3C4030403C 4428102844 4C9090907C 4464544C44 0008364100 0000770000 0041360800 0201020402')
    .split(' ').map(h => h.match(/../g).map(x => parseInt(x, 16)));
  const SPECIAL = { '\u00B0': [6, 9, 9, 6, 0], '\u2193': [16, 32, 127, 32, 16], '\u2191': [4, 2, 127, 2, 4] };
  const D = 9, LW = 16 * 6 * D + 5 * D, LH = 2 * 9 * D + 5 * D;
  const lcdC = document.createElement('canvas'); lcdC.width = LW; lcdC.height = LH;
  const lcdT = new T.Texture(lcdC); lcdT.colorSpace = SRGB; lcdT.anisotropy = 8;
  let lcdKey = '';
  function drawLcd(lines, on) {
    const k = lines.join('|') + on; if (k === lcdKey) return; lcdKey = k;
    const g = lcdC.getContext('2d'), f = g.createLinearGradient(0, 0, 0, LH);
    f.addColorStop(0, on ? '#1583f2' : '#10204c'); f.addColorStop(1, on ? '#0a5fd8' : '#0b173a');
    g.fillStyle = f; g.fillRect(0, 0, LW, LH);
    for (let l = 0; l < 2; l++) for (let c = 0; c < 16; c++) {
      const ch = (lines[l] || '')[c] || ' ', cols = SPECIAL[ch] || FONT[ch.charCodeAt(0) - 32] || FONT[31];
      for (let x = 0; x < 5; x++) for (let y = 0; y < 8; y++) {
        const lit = cols[x] >> y & 1;
        g.fillStyle = lit ? (on ? '#f4fbff' : '#4b66a6') : (on ? 'rgba(4,40,120,.17)' : 'rgba(0,0,0,.2)');
        g.fillRect(3 * D + (c * 6 + x) * D, 3 * D + (l * 9 + y) * D, D - 1.4, D - 1.4);
      }
    }
    lcdT.needsUpdate = true; touch();
  }

  // ---------- state ----------
  const needles = {}, dialGlow = [], spots = [];
  let lever, brandGlow, diskGlow, pwrGlow, ready = false, shown = false;
  const want = { cpu: 0, gpu: 0, ram: 0, level: 0, disk: 0, page: 0, power: 0, night: 0 };
  const cur = { cpu: 0, gpu: 0, ram: 0, level: -1, disk: 0, page: 0, power: 0, night: 0 };
  let nightT = 0;

  function build(root) {
    box.add(root); scene.updateMatrixWorld(true);
    const inv = box.matrixWorld.clone().invert(), groups = {}, C = {};
    const face = new T.Group(); box.add(face);         // tilted like the front: x right, y up the slope, z out
    root.traverse(o => {
      if (!o.isMesh) return;
      let n = o; while (/^solid/.test(n.name) && n.parent) n = n.parent;
      const name = n.name, m = inv.clone().multiply(o.matrixWorld), g = o.geometry;
      if (/^Front_panel/.test(name)) m.decompose(face.position, face.quaternion, face.scale);
      const isLever = /^Toggle_lever/.test(name);
      if (/^Needle/.test(name) || isLever) {
        const part = new T.Mesh(g, isLever ? mats.steel : mats.needle);
        m.decompose(part.position, part.quaternion, part.scale); box.add(part);
        if (isLever) lever = part;
        else needles[part.position.x < -.02 ? 'cpu' : part.position.x < .025 ? 'gpu' : 'ram'] = part;
        return;
      }
      const k = kind(name); if (!k) return;
      (groups[k] = groups[k] || []).push({ g, m });
      if (/^(Meter_ring|LCD_screen|Brand_label$|DISK_label|PWR_label|Toggle_body)/.test(name)) (C[name.replace(/_\d+$/, '')] = C[name.replace(/_\d+$/, '')] || []).push({ g, m });
    });
    box.remove(root);
    for (const k in groups) {
      const mesh = new T.Mesh(merge(groups[k]), mats[k]);
      mesh.castShadow = k !== 'ink' && k !== 'red'; mesh.receiveShadow = true; box.add(mesh);
    }
    face.updateMatrix();
    const toFace = face.matrix.clone().invert();
    const place = (item, lift) => {                      // centre and size of a part, on the tilted front
      const g = merge([{ g: item.g, m: toFace.clone().multiply(item.m) }]); g.computeBoundingBox();
      const b = g.boundingBox, c = b.getCenter(v()), s = b.getSize(v());
      return { x: c.x, y: c.y, z: b.max.z + lift, w: s.x, h: s.y };
    };
    const put = (mesh, p) => { mesh.position.set(p.x, p.y, p.z); face.add(mesh); return mesh; };
    const spot = (p, id, grow = 0) => {                  // invisible click target
      const m = put(plane(p.w + grow, p.h + grow, new T.MeshBasicMaterial({ transparent: true, opacity: 0, depthWrite: false })), { ...p, z: p.z + .004 });
      m.userData.id = id; spots.push(m);
    };

    const fromTop = radial([[0, '#fff'], [.25, '#9db9ff'], [.7, '#27407c'], [1, '#000']], .5, .1, .62);
    const halo = radial([[0, '#fff'], [.4, '#666'], [1, '#000']]);
    const glass = canvas(256, 256, (g, w) => {
      g.beginPath(); g.arc(w / 2, w / 2, w / 2 - 2, 0, 7); g.clip();
      const f = g.createLinearGradient(0, 0, w, w); f.addColorStop(0, 'rgba(255,255,255,.55)'); f.addColorStop(.36, 'rgba(255,255,255,.05)'); f.addColorStop(.37, 'rgba(255,255,255,0)'); f.addColorStop(.8, 'rgba(255,255,255,0)'); f.addColorStop(1, 'rgba(255,255,255,.22)');
      g.fillStyle = f; g.fillRect(0, 0, w, w);
    });
    const ringShape = canvas(256, 256, (g, w) => { g.fillStyle = '#000'; g.fillRect(0, 0, w, w); g.beginPath(); g.arc(w / 2, w / 2, w * .47, 0, 7); g.clip(); g.drawImage(fromTop.image, 0, 0); });
    for (const r of C.Meter_ring) {
      const p = place(r, 0);
      dialGlow.push(put(plane(p.w * .95, p.h * .95, glowMat(ringShape, 0xffffff)), { ...p, z: p.z - .0012 }));
      dialGlow.push(put(plane(p.w * 1.7, p.h * 1.7, glowMat(halo, 0x3d5fae)), { ...p, z: p.z + .0006 }));
      put(plane(p.w * .92, p.h * .92, new T.MeshBasicMaterial({ map: glass, transparent: true, opacity: .32, depthWrite: false })), { ...p, z: p.z - .0004 });
      spot(p, 'meter');
    }
    const L = place(C.LCD_screen[0], .00015);
    put(plane(L.w, L.h, new T.MeshBasicMaterial({ map: lcdT, toneMapped: false })), L); spot(L, 'lcd', .008);
    const B = place(C.Brand_label[0], .0008), K = place(C.DISK_label[0], .0008), W = place(C.PWR_label[0], .0008);
    brandGlow = put(plane(B.w * 1.35, B.h * 1.9, glowMat(halo, 0x6d5a3c)), B); spot(B, 'light');
    diskGlow = put(plane(K.w * 2, K.h * 2.8, glowMat(halo, 0x2a5cff)), K);
    pwrGlow = put(plane(W.w * 2.1, W.h * 3, glowMat(halo, 0xff2a16)), W);
    spot(place(C.Toggle_body[0], .004), 'switch', .012);

    if (!lcdKey) drawLcd(['  RetroMeter    ', '  warming up... '], true);
    gl.shadowMap.needsUpdate = true;
    ready = true; size(); if (!still) intro(); touch();
  }

  // ---------- camera ----------
  const VIEWS = { angle: [-.42, .5, 1, 1.02], front: [0, .62, 1, .92], side: [-1, .3, .42, 1.05], close: [0, .9, 1, .79] };
  let view = 'angle', fly = null;
  function goal(k) {
    const [x, y, z, s] = VIEWS[k], half = Math.tan(cam.fov * Math.PI / 360);
    const dist = Math.max(.118 / (half * cam.aspect), .088 / half) * s;
    return ctl.target.clone().add(v(x, y, z).normalize().multiplyScalar(dist));
  }
  function go(k, ms = 700) { view = k; if (still || !ms) { cam.position.copy(goal(k)); fly = null; } else fly = { from: cam.position.clone(), to: goal(k), t: 0, ms }; touch(); }
  function intro() { cam.position.copy(goal('side').multiplyScalar(1.5)); go('angle', 1700); }
  ctl.addEventListener('start', () => { fly = null; view = null; });
  function size() {
    const w = el.clientWidth, h = el.clientHeight; if (!w || !h) return;
    gl.setSize(w, h); cam.aspect = w / h; cam.updateProjectionMatrix();
    if (view && ready) { if (fly) fly.to = goal(view); else cam.position.copy(goal(view)); }
    touch();
  }
  new ResizeObserver(size).observe(el);

  // ---------- mouse ----------
  const ray = new T.Raycaster(), at = new T.Vector2();
  function hit(e) {
    const r = gl.domElement.getBoundingClientRect();
    at.set((e.clientX - r.left) / r.width * 2 - 1, 1 - (e.clientY - r.top) / r.height * 2);
    ray.setFromCamera(at, cam); const h = ray.intersectObjects(spots, false)[0];
    return h && h.object.userData.id;
  }
  let down = null; const handlers = {};
  gl.domElement.addEventListener('pointerdown', e => { down = [e.clientX, e.clientY]; });
  gl.domElement.addEventListener('pointerup', e => {
    if (down && Math.hypot(e.clientX - down[0], e.clientY - down[1]) < 5) { const id = hit(e); if (id && handlers.click) handlers.click(id); }
    down = null;
  });
  gl.domElement.addEventListener('pointermove', e => { if (!e.buttons) gl.domElement.style.cursor = hit(e) ? 'pointer' : 'grab'; });

  // ---------- the light curves of the firmware ----------
  let phase = 0, candle = .7, candleTo = .7, hold = 0, level = 0, effect = 0, speed = 5, base = 0;
  function light(dt) {
    const sp = speed / 5, rate = [0, .25, .9, 0, .7, .2 + base][effect] || 0; let w;
    phase = (phase + rate * sp * dt) % 1;
    const s = .5 - .5 * Math.cos(phase * 2 * Math.PI);
    if (effect === 1) w = .04 + .96 * s * s;
    else if (effect === 2) w = .08 + .92 * Math.exp(-(((phase - .12) / .055) ** 2)) + .55 * Math.exp(-(((phase - .36) / .075) ** 2));
    else if (effect === 3) {
      hold -= dt; if (hold <= 0) { candleTo = Math.random() < .12 ? .2 + .25 * Math.random() : .55 + .45 * Math.random(); hold = (.04 + .12 * Math.random()) / sp; }
      candle += (candleTo - candle) * Math.min(1, dt * 14 * sp); w = candle;
    } else if (effect === 4) w = phase < .5 ? 1 : 0;
    else if (effect === 5) w = .12 + .88 * s * s;
    else w = base;
    const max = (effect ? 6 : .39) * dt;
    level += Math.max(-max, Math.min(max, Math.min(1, w) - level));
    return level;
  }

  // ---------- frame ----------
  const Z = v(0, 0, 1), Y = v(0, 1, 0), q = new T.Quaternion(), tilt = new T.Quaternion();
  const POSE = { cpu: 30, gpu: 22, ram: 6 };
  const ease = (a, b, k) => Math.abs(b - a) < .0004 ? b : a + (b - a) * k;
  const easeNeedle = (a, b, k) => Math.abs(b - a) < .15 ? a : a + (b - a) * k;      // smaller moves can't be seen
  let last = 0, diskHold = 0, frames = 0;
  function frame(t) {
    requestAnimationFrame(frame);
    const gap = fly || t < moving ? 30 : document.hasFocus() ? 48 : 80;     // 30 pictures a second while turning, else 20, 12 in the background
    if (t - last < gap - 4) return;
    const real = t - last, dt = Math.min(.1, real / 1000); last = t;
    if (!ready) return;

    if (fly) {
      fly.t += Math.min(real, 250); const k = Math.min(1, fly.t / fly.ms), e = 1 - (1 - k) ** 3;
      cam.position.lerpVectors(fly.from, fly.to, e); if (k === 1) fly = null; touch();
    }
    ctl.update();

    for (const k of ['cpu', 'gpu', 'ram']) {
      const n = easeNeedle(cur[k], want[k], Math.min(1, dt * (want[k] > cur[k] ? 12 : 5)));
      if (n !== cur[k] || !shown) {
        cur[k] = n; const o = needles[k];
        o.userData.q = o.userData.q || o.quaternion.clone();
        o.quaternion.copy(o.userData.q).multiply(q.setFromAxisAngle(Z, (35 - .7 * n - POSE[k]) * Math.PI / 180)); touch();
      }
    }
    const lv = light(dt) * want.level;                    // the effect, then the brightness slider
    nightT = ease(nightT, want.night, Math.min(1, dt * 5));
    const pw = ease(cur.power, want.power, Math.min(1, dt * 6));
    if (diskHold > 0) diskHold -= dt; else if (want.disk > 0 && Math.random() < .12 + want.disk * .6) diskHold = .04 + .05 * Math.random();
    const dk = diskHold > 0 ? 1 : 0;
    if (Math.abs(lv - cur.level) > .006 || nightT !== cur.night || dk !== cur.disk || pw !== cur.power || !shown) {
      cur.level = lv; cur.night = nightT; cur.disk = dk; cur.power = pw;
      const l = Math.pow(lv, .7), n = nightT;             // the eye sees dim light brighter than the numbers say
      scene.environmentIntensity = .42 - .34 * n; key.intensity = 1.7 - 1.62 * n; rim.intensity = .5 - .15 * n;
      mats.dial.emissiveIntensity = l * (.12 + .38 * n); mats.housing.emissiveIntensity = l * .3;
      mats.brand.emissiveIntensity = l * (.12 + .4 * n);
      mats.red.emissiveIntensity = l * .3; mats.needle.emissiveIntensity = .1 + l * .35;
      dialGlow.forEach((m, i) => { m.material.opacity = i % 2 ? l * (.12 + .5 * n) : l * (.34 + .3 * n); });
      brandGlow.material.opacity = l * (.12 + .5 * n);
      spill.intensity = l * (.012 + .03 * n); pool.material.opacity = l * (.04 + .14 * n);
      mats.disk.emissiveIntensity = dk * 1.1; mats.disk.color.setHex(dk ? 0x6d92ea : 0xefe6d0); diskGlow.material.opacity = dk * (.35 + .4 * n);
      mats.pwr.emissiveIntensity = pw * (1.1 + .1 * n); mats.pwr.color.setHex(pw > .5 ? 0xd8564a : 0xefe6d0); pwrGlow.material.opacity = pw * (.3 + .4 * n);
      document.documentElement.style.setProperty('--lit', l.toFixed(3));
      touch();
    }
    const pg = ease(cur.page, want.page, Math.min(1, dt * 16));
    if (pg !== cur.page) {
      cur.page = pg; lever.userData.q = lever.userData.q || lever.quaternion.clone();
      lever.quaternion.copy(lever.userData.q).multiply(tilt.setFromAxisAngle(Y, pg * .3)); touch();
    }
    if (!dirty) return;
    dirty = false; shown = true; frames++;
    gl.render(scene, cam);
  }

  fetch('model.glb').then(r => r.arrayBuffer()).then(b => new T.GLTFLoader().parse(b, '', g => { build(g.scene); requestAnimationFrame(frame); if (handlers.ready) handlers.ready(); }, fail)).catch(fail);
  function fail(e) { if (handlers.fail) handlers.fail(String(e && e.message || e)); }

  return {
    on: (k, f) => { handlers[k] = f; }, go, lcd: drawLcd,
    values: (c, g, r, disk) => { want.cpu = c; want.gpu = g; want.ram = r; want.disk = disk; },
    light: (e, sp, b, bright) => { effect = e; speed = sp; base = b; want.level = bright; },
    page: p => { want.page = p; },                        // -1 left, 0 centre, 1 right
    power: on => { want.power = on ? 1 : 0; },
    night: on => { want.night = on ? 1 : 0; },
    frames: () => frames,
  };
})();
