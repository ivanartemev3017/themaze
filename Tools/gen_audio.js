// Synthesizes every horror/cinematic sound of the game (no third-party samples, no licences to track).
// Usage: node Tools/gen_audio.js <outDir>      Output: 22.05 kHz mono 16-bit WAV.
const fs = require('fs'), path = require('path');
const R = 22050, out = process.argv[2] || 'Assets/_Project/Art/Audio';
fs.mkdirSync(out, { recursive: true });

let seed = 12345;
const rnd = () => ((seed = (seed * 1103515245 + 12345) & 0x7fffffff) / 0x7fffffff);
const noise = () => rnd() * 2 - 1;
const buf = s => new Float32Array(Math.ceil(s * R));
const clamp = (v, a, b) => Math.max(a, Math.min(b, v));
const env = (t, a, d) => (t < 0 ? 0 : t < a ? t / a : Math.exp(-(t - a) / d));
const smooth = (a, b, x) => { x = clamp((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x); };

// State-variable filter; f may be a number or a function of time.
function svf(x, f, q, mode) {
  const y = new Float32Array(x.length); let lo = 0, bp = 0;
  for (let i = 0; i < x.length; i++) {
    const fc = typeof f === 'function' ? f(i / R) : f;
    const k = 2 * Math.sin(Math.PI * clamp(fc, 20, 3600) / R);
    for (let s = 0; s < 2; s++) { const hi = x[i] - lo - bp / q; bp += k * 0.5 * hi; lo += k * 0.5 * bp; }
    y[i] = mode === 'lp' ? lo : mode === 'bp' ? bp / q : x[i] - lo - bp / q;
  }
  return y;
}
const mix = (dst, src, g = 1, at = 0) => { const o = Math.round(at * R); for (let i = 0; i < src.length && i + o < dst.length; i++) dst[i + o] += src[i] * g; return dst; };
const fill = (s, fn) => { const b = buf(s); for (let i = 0; i < b.length; i++) b[i] = fn(i / R); return b; };
const drive = (x, g) => x.map(v => Math.tanh(v * g));

// Small Schroeder reverb: the "stone corridor" every sound lives in.
function reverb(x, wet, decay, damp = 0.35) {
  const combs = [1116, 1277, 1422, 1617, 1789].map(n => ({ b: new Float32Array(n), i: 0, f: 0 }));
  const aps = [225, 341, 556].map(n => ({ b: new Float32Array(n), i: 0 }));
  const y = new Float32Array(x.length);
  for (let i = 0; i < x.length; i++) {
    let s = 0;
    for (const c of combs) { const v = c.b[c.i]; c.f = v * (1 - damp) + c.f * damp; c.b[c.i] = x[i] + c.f * decay; c.i = (c.i + 1) % c.b.length; s += v; }
    s /= combs.length;
    for (const a of aps) { const v = a.b[a.i]; const o = v - s * 0.5; a.b[a.i] = s + v * 0.5; a.i = (a.i + 1) % a.b.length; s = o; }
    y[i] = x[i] * (1 - wet * 0.5) + s * wet;
  }
  return y;
}
// Makes a clip loop seamlessly by cross-fading its tail into its head.
function loop(x, fade) {
  const n = Math.round(fade * R), len = x.length - n, y = x.slice(0, len);
  for (let i = 0; i < n; i++) { const k = i / n; y[i] = x[i] * Math.sqrt(k) + x[len + i] * Math.sqrt(1 - k); }
  return y;
}
function save(name, x, peak = 0.9, isLoop = false) {
  let m = 1e-6, dc = 0; for (const v of x) dc += v; dc /= x.length;
  for (const v of x) m = Math.max(m, Math.abs(v - dc));
  const g = peak / m, n = x.length, b = Buffer.alloc(44 + n * 2), fo = isLoop ? 0 : Math.min(n, 0.03 * R);
  b.write('RIFF', 0); b.writeUInt32LE(36 + n * 2, 4); b.write('WAVEfmt ', 8); b.writeUInt32LE(16, 16); b.writeUInt16LE(1, 20); b.writeUInt16LE(1, 22);
  b.writeUInt32LE(R, 24); b.writeUInt32LE(R * 2, 28); b.writeUInt16LE(2, 32); b.writeUInt16LE(16, 34); b.write('data', 36); b.writeUInt32LE(n * 2, 40);
  let rms = 0;
  for (let i = 0; i < n; i++) { let v = (x[i] - dc) * g; if (fo && i > n - fo) v *= (n - i) / fo; if (fo && i < 0.003 * R) v *= i / (0.003 * R); rms += v * v; b.writeInt16LE(Math.round(clamp(v, -1, 1) * 32767), 44 + i * 2); }
  fs.writeFileSync(path.join(out, name + '.wav'), b);
  console.log(name.padEnd(12), (n / R).toFixed(2) + 's', 'rms', Math.sqrt(rms / n).toFixed(3));
}
const white = s => fill(s, noise);

// ── impacts ───────────────────────────────────────────────────────────────
{ // Slow-motion hit: falling sub plus growl harmonics so phone speakers still carry it.
  let ph = 0; const x = fill(1.9, t => { const f = 34 + 95 * Math.exp(-t * 5); ph += 2 * Math.PI * f / R; return (Math.sin(ph) + 0.5 * Math.sin(ph * 2) + 0.35 * Math.sin(ph * 3 + 0.5)) * env(t, 0.004, 0.5); });
  const n = svf(white(1.9), t => 200 + 1600 * Math.exp(-t * 9), 0.8, 'lp'); for (let i = 0; i < n.length; i++) n[i] *= env(i / R, 0.002, 0.14);
  save('boom', reverb(mix(drive(x, 1.9), n, 0.9), 0.35, 0.82));
}
{ // Tonnes of stone landing, then loose gravel.
  const s = 2.2, x = buf(s);
  const hit = svf(white(s), t => 260 + 2400 * Math.exp(-t * 16), 0.9, 'lp'); for (let i = 0; i < hit.length; i++) hit[i] *= env(i / R, 0.001, 0.16);
  let ph = 0; const sub = fill(s, t => { ph += 2 * Math.PI * (48 + 60 * Math.exp(-t * 20)) / R; return Math.sin(ph) * env(t, 0.002, 0.22); });
  mix(x, drive(hit, 2.2), 1); mix(x, sub, 0.9);
  for (let k = 0; k < 46; k++) { const at = 0.08 + Math.pow(rnd(), 1.7) * 1.4, f = 700 + rnd() * 2600, g = 0.28 * Math.exp(-at * 1.6) * (0.3 + rnd()); mix(x, fill(0.05, t => noise() * Math.exp(-t * 130) * 0.6 + Math.sin(2 * Math.PI * f * t) * Math.exp(-t * 170)), g, at); }
  save('slam', reverb(x, 0.4, 0.8));
}
{ // Gravel and dust running off a wall top.
  const s = 2.6, x = buf(s);
  for (let k = 0; k < 170; k++) { const at = Math.pow(rnd(), 1.3) * 2.2, f = 900 + rnd() * 2400; mix(x, fill(0.04, t => (noise() * 0.7 + Math.sin(2 * Math.PI * f * t) * 0.5) * Math.exp(-t * 160)), 0.15 + rnd() * 0.5 * Math.exp(-at), at); }
  const hiss = svf(white(s), 1900, 0.7, 'bp'); for (let i = 0; i < hiss.length; i++) hiss[i] *= 0.4 * env(i / R, 0.15, 0.8);
  save('crumble', reverb(mix(x, hiss), 0.3, 0.7), 0.8);
}
{ // Iron portcullis: inharmonic partials.
  const parts = [[211, 1], [347, .7], [563, .8], [797, .5], [1181, .45], [1733, .3], [2411, .2]], x = buf(2.4);
  for (const [at, g] of [[0, 1], [0.32, .5], [0.55, .6], [0.95, 1.1]]) mix(x, fill(1.4, t => parts.reduce((a, [f, w]) => a + w * Math.sin(2 * Math.PI * f * (1 + 0.004 * at) * t) * Math.exp(-t * (3 + f / 420)), 0) + noise() * Math.exp(-t * 60) * 1.5), g, at);
  save('gate', reverb(x, 0.45, 0.85), 0.8);
}
// ── camera / time ─────────────────────────────────────────────────────────
{ const s = 0.75, w = svf(white(s), t => 250 + 2900 * Math.pow(t / s, 2), 1.6, 'bp'); for (let i = 0; i < w.length; i++) { const k = i / w.length; w[i] *= Math.pow(k, 2.2) * (1 - smooth(0.93, 1, k)); } save('whoosh_in', w, 0.8); }
{ const s = 0.8, w = svf(white(s), t => 200 + 2700 * Math.exp(-t * 5), 1.6, 'bp'); for (let i = 0; i < w.length; i++) w[i] *= env(i / R, 0.03, 0.2); save('whoosh_out', w, 0.8); }

// ── the spider ────────────────────────────────────────────────────────────
{ // Chitter: mandibles, dry and close. Irregular bursts of clicks, no voice in it at all.
  const s = 1.15, x = buf(s); let t = 0.01;
  for (const [n, gap] of [[9, 0.021], [6, 0.034], [11, 0.018], [4, 0.055]]) {
    for (let k = 0; k < n; k++) {
      const f = 1250 + rnd() * 1500, d = 260 + rnd() * 160, g = (0.45 + 0.55 * rnd()) * (1 - 0.45 * k / n);
      mix(x, fill(0.03, u => (Math.sin(2 * Math.PI * f * u) * 0.7 + Math.sin(2 * Math.PI * f * 0.43 * u) * 0.5 + noise() * 0.7) * Math.exp(-u * d)), g, t);
      t += gap * (0.75 + 0.5 * rnd());
    }
    t += 0.05 + rnd() * 0.07;
  }
  save('chitter', reverb(svf(x, 3000, 0.8, 'lp'), 0.3, 0.74), 0.8);
}
{ // Bite: a dull blow, a short wet crunch, three clicks at the ear, silence.
  const s = 1.5, x = buf(s);
  mix(x, fill(0.5, t => Math.sin(2 * Math.PI * (62 * t - 26 * t * t)) * Math.exp(-t * 9) * Math.min(1, t * 400)), 1);
  const c = svf(white(0.2), t => 1700 * Math.exp(-t * 11) + 260, 1.1, 'lp'); for (let i = 0; i < c.length; i++) { const t = i / R; c[i] *= Math.exp(-t * 20) * (0.35 + 0.65 * Math.pow(Math.abs(Math.sin(2 * Math.PI * 41 * t + 3 * Math.sin(t * 90))), 3)); }
  mix(x, c, 1.5, 0.045);
  for (const [at, g] of [[0.46, 0.20], [0.54, 0.15], [0.71, 0.10]]) mix(x, fill(0.03, u => (Math.sin(2 * Math.PI * 1500 * u) + noise() * 0.6) * Math.exp(-u * 300)), g, at);
  save('bite', reverb(drive(x, 1.5), 0.22, 0.7), 0.95);
}
{ // Eight hard feet on stone. Loops.
  const s = 1.2, x = buf(s + 0.1);
  for (let step = 0; step < 6; step++) for (let l = 0; l < 4; l++) { const at = step * 0.2 + l * 0.034 + rnd() * 0.012, f = 1500 + rnd() * 1900; mix(x, fill(0.03, t => (Math.sin(2 * Math.PI * f * t) * 0.8 + noise() * 0.6) * Math.exp(-t * 230)), 0.5 + rnd() * 0.5, at); }
  save('skitter', loop(x, 0.1), 0.7, true);
}
{ // Low hiss as it notices you.
  const s = 1.1, h = svf(white(s), t => 2600 + 700 * Math.sin(t * 9), 1.1, 'bp'); for (let i = 0; i < h.length; i++) { const t = i / R; h[i] *= smooth(0, 0.12, t) * Math.exp(-Math.max(0, t - 0.4) * 5) * (0.75 + 0.25 * Math.sin(2 * Math.PI * 38 * t)); }
  save('hiss', reverb(h, 0.25, 0.7), 0.75);
}
// ── the runner ────────────────────────────────────────────────────────────
{ // Panicked breathing. Loops (two breaths, slightly different).
  const s = 2.4, x = buf(s + 0.1);
  const breath = (len, f, q) => { const n = svf(white(len), t => f * (1 + 0.25 * Math.sin(Math.PI * t / len)), q, 'bp'), m = svf(white(len), f * 2.1, 2, 'bp'); return n.map((v, i) => (v + m[i] * 0.5) * Math.pow(Math.sin(Math.PI * i / n.length), 1.4)); };
  mix(x, breath(0.42, 1500, 1.3), 0.7, 0.02); mix(x, breath(0.6, 820, 1.5), 1, 0.5); mix(x, breath(0.38, 1650, 1.3), 0.75, 1.24); mix(x, breath(0.62, 760, 1.5), 0.95, 1.68);
  save('breath', loop(x, 0.08), 0.7, true);
}
{ const h = fill(0.95, t => { const th = u => (u < 0 ? 0 : (Math.sin(2 * Math.PI * (74 * u - 70 * u * u)) + 0.55 * Math.sin(2 * Math.PI * (148 * u - 120 * u * u))) * Math.exp(-u * 17) * Math.min(1, u * 300)); return th(t) + 0.75 * th(t - 0.24); }); save('heart', drive(h, 1.6), 0.95, true); }
for (let k = 1; k <= 4; k++) { const f = 95 + k * 13, g = svf(white(0.22), 1300 + k * 230, 0.9, 'bp'); save('step' + k, fill(0.22, t => 0).map((_, i) => { const t = i / R; return Math.sin(2 * Math.PI * f * t) * Math.exp(-t * 48) * 0.8 + g[i] * (Math.exp(-t * 70) * 0.8 + 0.35 * env(t - 0.05, 0.01, 0.03)); }), 0.6); }
{ const n = svf(white(1.3), t => 1500 - 700 * t, 1.2, 'bp'); save('relief', n.map((v, i) => v * Math.pow(Math.sin(Math.PI * Math.pow(i / n.length, 0.6)), 1.5)), 0.6); }

// ── dread ─────────────────────────────────────────────────────────────────
{ // Scraped string cluster.
  const s = 2.6, freqs = [233, 247, 262, 277.5, 466, 494.5, 523, 740, 784.5], ph = freqs.map(() => rnd() * 6);
  const x = fill(s, t => { let a = 0; freqs.forEach((f, i) => { ph[i] += (f * (1 + 0.006 * Math.sin(2 * Math.PI * (5 + i * 0.37) * t) + 0.05 * t / s)) / R; const p = ph[i] % 1; a += (p * 2 - 1) * (i > 5 ? 0.6 : 1); }); return a / freqs.length * (smooth(0, 0.05, t) * 0.55 + smooth(0.05, 0.5, t) * 0.45) * Math.exp(-Math.max(0, t - 0.55) * 2.3); });
  const n = svf(white(s), 2300, 2, 'bp'); save('sting', reverb(mix(svf(x, t => 900 + 2300 * smooth(0, 0.4, t), 1.1, 'lp'), n.map((v, i) => v * env(i / R, 0.02, 0.3)), 0.25), 0.45, 0.86), 0.9);
}
{ // Night falls: a sinking drone under a crowd of whispers.
  const s = 3.6; let a = 0, b = 0, c = 0;
  const x = fill(s, t => { const f = 150 * Math.pow(0.42, t / s); a += f / R; b += f * 1.059 / R; c += f * 0.5 / R; return (Math.sin(2 * Math.PI * a) + 0.8 * Math.sin(2 * Math.PI * b) + Math.sin(2 * Math.PI * c) + 0.4 * ((a * 2) % 1 - .5)) * smooth(0, 0.5, t) * (1 - smooth(3.1, 3.6, t)); });
  const w = svf(white(s), t => 1700 + 900 * Math.sin(t * 7.3) * Math.sin(t * 3.1), 3, 'bp'); for (let i = 0; i < w.length; i++) { const t = i / R; w[i] *= smooth(0.6, 3, t) * Math.pow(Math.abs(Math.sin(t * 11 + 2 * Math.sin(t * 5.3))), 2); }
  save('night', reverb(mix(drive(x, 1.1), w, 1.3), 0.5, 0.88), 0.9);
}
{ // Thunder: a crack, then rolling brown noise.
  const s = 4.8, br = buf(s); let l = 0; for (let i = 0; i < br.length; i++) { l = l * 0.995 + noise() * 0.09; br[i] = l; }
  const rolls = [[0, 1, .35], [.45, .8, .5], [1.1, .9, .6], [2.0, .5, .9]];
  const x = br.map((v, i) => { const t = i / R; return v * rolls.reduce((a, [at, g, d]) => a + g * env(t - at, 0.05, d), 0); });
  const cr = svf(white(s), 1500, 0.7, 'bp'); for (let i = 0; i < cr.length; i++) { const t = i / R; cr[i] *= env(t, 0.002, 0.09) + 0.5 * env(t - 0.13, 0.002, 0.06); }
  save('thunder', reverb(drive(mix(x, cr, 0.7), 1.8), 0.4, 0.88), 0.9);
}
{ // Wind over the walls. Loops.
  const s = 9, n = svf(white(s + 1), t => 330 + 170 * Math.sin(2 * Math.PI * t / 9) + 90 * Math.sin(2 * Math.PI * t / 3 + 1), 3.5, 'bp'), h = svf(white(s + 1), t => 900 + 300 * Math.sin(2 * Math.PI * t / 4.5), 6, 'bp');
  save('wind', loop(n.map((v, i) => { const t = i / R; return v * (0.7 + 0.3 * Math.sin(2 * Math.PI * t / 4.5)) + h[i] * 0.25; }), 1), 0.6, true);
}
{ // Slipped through: bright rush with a rising fifth.
  const x = fill(1.0, t => (Math.sin(2 * Math.PI * 587 * t) + 0.7 * Math.sin(2 * Math.PI * 880 * Math.max(0, t - 0.09))) * env(t, 0.005, 0.22) * 0.5); const w = svf(white(1.0), t => 500 + 2800 * t, 1.4, 'bp'); save('slip', reverb(mix(x, w.map((v, i) => v * env(i / R, 0.05, 0.2)), 0.8), 0.35, 0.8), 0.8);
}

// ── the metronome ─────────────────────────────────────────────────────────
// A block of hard wood in a stone hall. Two pitches take turns; the deep one is for slow motion.
for (const [name, k, len, wet, dec, hall] of [['tick', 1, 0.9, 1, 1, 0.80], ['tock', 0.84, 0.9, 1, 1, 0.80], ['tick_deep', 0.40, 2.4, 1.5, 0.42, 0.90]]) {
  const modes = [[1130, 1, 46], [1790, 0.55, 64], [2710, 0.34, 95], [4350, 0.16, 150], [236, 0.42, 34]];
  const x = fill(len, t => modes.reduce((a, [f, g, d]) => a + g * Math.sin(2 * Math.PI * f * k * t) * Math.exp(-t * d * dec), 0) * Math.min(1, t * 2500) + noise() * Math.exp(-t * 900) * 0.5);
  save(name, reverb(x, 0.26 * wet, hall, 0.45), 0.8);
}
