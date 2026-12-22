// Score of the game, assembled from live recordings of VSCO 2 Community Edition (CC0, github.com/sgossner/VSCO-2-CE).
// node Tools/gen_music.js <samples dir> <out dir> [world]
// Every world is four seamless layers of equal length that the game mixes by danger: bed, pulse, drums, peak + one hit.
const fs = require('fs'), path = require('path');
const [, , SMP, OUT, ONLY] = process.argv;
const R = 32000, TAU = Math.PI * 2;
let seed = 7; const rnd = () => (seed = (seed * 1664525 + 1013904223) >>> 0) / 4294967296;

// ── samples ───────────────────────────────────────────────────────────────
const cache = {};
function wav(name) {
  if (cache[name]) return cache[name];
  const b = fs.readFileSync(path.join(SMP, name + '.wav'));
  let p = 12, fmt, data;
  while (p + 8 <= b.length) { const id = b.toString('ascii', p, p + 4), n = b.readUInt32LE(p + 4); if (id === 'fmt ') fmt = p + 8; if (id === 'data') { data = p + 8; var len = Math.min(n, b.length - data); break; } p += 8 + n + (n & 1); }
  const ch = b.readUInt16LE(fmt + 2), rate = b.readUInt32LE(fmt + 4), bits = b.readUInt16LE(fmt + 14), B = bits / 8, n = Math.floor(len / (B * ch));
  const get = o => bits === 24 ? b.readIntLE(o, 3) / 8388608 : bits === 16 ? b.readInt16LE(o) / 32768 : b.readFloatLE(o);
  const l = new Float32Array(n), r = new Float32Array(n);
  for (let i = 0; i < n; i++) { l[i] = get(data + i * B * ch); r[i] = ch > 1 ? get(data + i * B * ch + B) : l[i]; }
  let pk = 1e-6; for (let i = 0; i < n; i++) pk = Math.max(pk, Math.abs(l[i]), Math.abs(r[i]));
  let on = 0; while (on < n && Math.max(Math.abs(l[on]), Math.abs(r[on])) < pk * 0.06) on++;
  on = Math.max(0, on - Math.round(0.002 * rate));
  if (/spic|Spic|susvib|SusVib|Trem|trem|timp-snare/.test(name)) {
    // Bows speak late: start where the note has really begun, so that it lands on the beat.
    const H = Math.round(0.005 * rate), e = []; for (let i = on; i + H < Math.min(n, on + rate); i += H) { let q = 0; for (let j = 0; j < H; j++) q += l[i + j] * l[i + j]; e.push(q); }
    const m = Math.max(...e), k = /pic/.test(name) || /timp/.test(name) ? 0.16 : 0.05; on += Math.max(0, e.findIndex(v => v > m * k)) * H;
  }
  const g = 1 / pk;
  return cache[name] = { l: l.subarray(on).map(v => v * g), r: r.subarray(on).map(v => v * g), rate };
}
/** Real pitch of a tonal sample (file names of the library disagree about octaves). */
function pitch(name) {
  const s = wav(name); if (s.f) return s.f;
  const a = Math.min(Math.round(0.12 * s.rate), s.l.length >> 2), N = Math.min(8192, s.l.length - a - 2600);
  let best = 0, at = 0; const c = [];
  for (let lag = 40; lag < 2500; lag++) { let x = 0, e = 1e-9, e2 = 1e-9; for (let i = 0; i < N; i += 2) { const u = s.l[a + i], v = s.l[a + i + lag]; x += u * v; e += u * u; e2 += v * v; } c[lag] = x / Math.sqrt(e * e2); if (c[lag] > best) best = c[lag]; }
  for (let lag = 41; lag < 2499; lag++) if (c[lag] > best * 0.93 && c[lag] >= c[lag - 1] && c[lag] >= c[lag + 1]) { at = lag; break; }
  return s.f = s.rate / (at || 100);
}
const hz = m => 440 * 2 ** ((m - 69) / 12);
const cls = { C: 0, D: 2, E: 4, F: 5, G: 7, A: 9, B: 11 };
/** Instrument: sample names → nearest recorded note, transposed. */
function inst(names) {
  const set = names.map(n => {
    const m = n.replace(/^(BKCtbss_\w+?_|spic_|susvib_|trem_|VlnEns_Trem_|Violas_spic_|LDFlute_expvib_|PSBassoon_)/, '').match(/^([A-G])(s?)/);
    const pc = cls[m[1]] + (m[2] ? 1 : 0); let midi = 69 + 12 * Math.log2(pitch(n) / 440);
    midi = pc + 12 * Math.round((midi - pc) / 12); // trust the letter, measure the octave
    return { n, midi };
  });
  return midi => { let b = 1e9; for (const s of set) b = Math.min(b, Math.abs(s.midi - midi)); const c = set.filter(s => Math.abs(s.midi - midi) === b); const s = c[Math.floor(rnd() * c.length)]; return [s.n, midi - s.midi]; };
}
const all = fs.readdirSync(SMP).filter(f => f.endsWith('.wav')).map(f => f.slice(0, -4));
const pick = re => all.filter(n => re.test(n));

// ── stems ─────────────────────────────────────────────────────────────────
class Stem {
  constructor(n) { this.n = n; this.l = new Float32Array(n); this.r = new Float32Array(n); this.sl = new Float32Array(n); this.sr = new Float32Array(n); }
  /** Adds a sample at t seconds; tails wrap around the loop point, so the loop has no seam. */
  add(name, t, o = {}) {
    const s = wav(name), { g = 1, pan = 0, semi = 0, len = 99, a = 0.001, rel = 0.06, send = 0.25, lp = 13000, hp = 0, rev = false, off = 0 } = o;
    const step = s.rate / R * 2 ** (semi / 12), total = Math.min(Math.floor((s.l.length - 2 - off * s.rate) / step), Math.round((len + rel) * R));
    const gl = g * Math.cos((pan + 1) * Math.PI / 4) * 1.2, gr = g * Math.sin((pan + 1) * Math.PI / 4) * 1.2;
    const start = Math.round(t * R), A = Math.max(1, a * R), E = Math.max(1, rel * R), k = lp ? 1 - Math.exp(-TAU * lp / R) : 1, h = hp ? 1 - Math.exp(-TAU * hp / R) : 0;
    let zl = 0, zr = 0, hl = 0, hr = 0;
    for (let i = 0; i < total; i++) {
      const x = off * s.rate + (rev ? total - 1 - i : i) * step, j = x | 0, f = x - j;
      let e = Math.min(1, i / A) * Math.min(1, (total - i) / E);
      let u = (s.l[j] + (s.l[j + 1] - s.l[j]) * f) * e, v = (s.r[j] + (s.r[j + 1] - s.r[j]) * f) * e;
      zl += (u - zl) * k; zr += (v - zr) * k; u = zl; v = zr;
      if (h) { hl += (u - hl) * h; hr += (v - hr) * h; u -= hl; v -= hr; }
      const q = (((start + i) % this.n) + this.n) % this.n;
      this.l[q] += u * gl; this.r[q] += v * gr; this.sl[q] += u * gl * send; this.sr[q] += v * gr * send;
    }
  }
  /** A human breath: noise shaped by throat formants. dir 1 = in, -1 = out. */
  breath(t, len, g, dir = -1, pan = 0, send = 0.3) {
    const n = Math.round(len * R), fs = dir > 0 ? [900, 2300, 4100] : [520, 1350, 2900], st = fs.map(() => [0, 0]);
    const start = Math.round(t * R), gl = Math.cos((pan + 1) * Math.PI / 4), gr = Math.sin((pan + 1) * Math.PI / 4);
    for (let i = 0; i < n; i++) {
      const k = i / n, e = dir > 0 ? Math.sin(Math.PI * k ** 1.6) : Math.min(1, k * 14) * (1 - k) ** 1.7, w = rnd() * 2 - 1; let y = 0;
      for (let q = 0; q < fs.length; q++) { const f = fs[q] * (1 + 0.12 * (dir > 0 ? k : -k)), rr = 0.968, c = 2 * rr * Math.cos(TAU * f / R), o = w + c * st[q][0] - rr * rr * st[q][1]; st[q][1] = st[q][0]; st[q][0] = o; y += o * [0.05, 0.035, 0.02][q]; }
      y *= e * g; const q = (((start + i) % this.n) + this.n) % this.n;
      this.l[q] += y * gl; this.r[q] += y * gr; this.sl[q] += y * gl * send; this.sr[q] += y * gr * send;
    }
  }
  /** Stone hall. Runs the loop twice so that the end of the tail is already there at the beginning. */
  hall(size = 1, decay = 0.80, damp = 0.35, wet = 1) {
    const D = [1557, 1617, 1491, 1422, 1277, 1356].map(d => Math.round(d * size * 1.6 * R / 44100)), run = (inp, off) => {
      const out = new Float32Array(this.n), L = D.map(d => ({ b: new Float32Array(d + off), i: 0, z: 0 })), AP = [556, 441, 225].map(d => ({ b: new Float32Array(d + off), i: 0 }));
      const pre = Math.round(0.022 * R);
      for (let pass = 0; pass < 2; pass++) for (let i = 0; i < this.n; i++) {
        const x = inp[(i - pre + this.n) % this.n]; let y = 0;
        for (const c of L) { const v = c.b[c.i]; c.z = v * (1 - damp) + c.z * damp; c.b[c.i] = x + c.z * decay; c.i = (c.i + 1) % c.b.length; y += v; }
        y /= L.length; for (const c of AP) { const v = c.b[c.i], o = v - y * 0.5; c.b[c.i] = y + v * 0.5; c.i = (c.i + 1) % c.b.length; y = o; }
        if (pass) out[i] = y;
      }
      return out;
    };
    const a = run(this.sl, 0), b = run(this.sr, 23);
    for (let i = 0; i < this.n; i++) { this.l[i] += (a[i] * 0.8 + b[i] * 0.2) * wet; this.r[i] += (b[i] * 0.8 + a[i] * 0.2) * wet; }
    return this;
  }
  /** Level by loudness (rms of the loudest half), then a soft ceiling. */
  master(rms, ceil = 0.89) {
    const W = Math.round(0.4 * R), e = []; for (let i = 0; i + W <= this.n; i += W) { let s = 0; for (let j = i; j < i + W; j++) s += this.l[j] ** 2 + this.r[j] ** 2; e.push(s / (2 * W)); }
    e.sort((x, y) => y - x); const top = e.slice(0, Math.max(1, e.length >> 1)), cur = Math.sqrt(top.reduce((p, c) => p + c, 0) / top.length), g = rms / Math.max(1e-6, cur);
    const f = v => { const x = v * g, a = Math.abs(x), t = 0.55; return a < t ? x : Math.sign(x) * (t + (ceil - t) * Math.tanh((a - t) / (ceil - t))); };
    for (let i = 0; i < this.n; i++) { this.l[i] = f(this.l[i]); this.r[i] = f(this.r[i]); }
    return this;
  }
  /** Rhythm is stored mono, atmosphere stereo. Unity compresses the files when it builds the game. */
  save(file, mono) {
    const c = mono ? 1 : 2, b = Buffer.alloc(44 + this.n * 2 * c); b.write('RIFF', 0); b.writeUInt32LE(b.length - 8, 4); b.write('WAVEfmt ', 8); b.writeUInt32LE(16, 16); b.writeUInt16LE(1, 20); b.writeUInt16LE(c, 22); b.writeUInt32LE(R, 24); b.writeUInt32LE(R * 2 * c, 28); b.writeUInt16LE(2 * c, 32); b.writeUInt16LE(16, 34); b.write('data', 36); b.writeUInt32LE(this.n * 2 * c, 40);
    for (let i = 0; i < this.n; i++) if (mono) b.writeInt16LE(Math.round((this.l[i] + this.r[i]) * 16383), 44 + i * 2); else { b.writeInt16LE(Math.round(this.l[i] * 32767), 44 + i * 4); b.writeInt16LE(Math.round(this.r[i] * 32767), 46 + i * 4); }
    fs.writeFileSync(file, b);
  }
}

// ── orchestra ─────────────────────────────────────────────────────────────
const I = {
  cSpic: inst(pick(/^spic_/)), bSpic: inst(pick(/^BKCtbss_Spic_/)), vSpic: inst(pick(/^Violas_spic_/)), cSus: inst(pick(/^susvib_.*_v3_1/)), cSoft: inst(pick(/^susvib_.*_v1_1/)),
  bSus: inst(pick(/^BKCtbss_SusVib_.*v3/)), cTrem: inst(pick(/^trem_/)), vnTrem: inst(pick(/^VlnEns_Trem_/)), flute: inst(pick(/^LDFlute_expvib_/)), reed: inst(pick(/^PSBassoon_/)),
};
const rr = {}; const hit = re => { const k = re.source, a = rr[k] || (rr[k] = { l: pick(re), i: 0 }); if (!a.l.length) throw Error('no sample ' + k); return a.l[a.i++ % a.l.length]; };
const note = (st, ins, midi, t, o = {}) => { const [n, d] = I[ins](midi); st.add(n, t, { ...o, semi: d + (o.semi || 0) }); };
const BD = v => hit(new RegExp(`^BDrumNewhit_v${v}_`)), TM = (d, v) => hit(new RegExp(`^Timpani${d}_Hit_v${v}_`));

/** variant 'b' is a second piece of the same world, played over the drums and the hit of the first one. */
function world(name, bpm, bars, compose, variant) {
  if (variant) name += '_' + variant;
  if (ONLY && ONLY !== name) return;
  seed = 7; const beat = 60 / bpm, n = Math.round(bars * 4 * beat * R), S = { bed: new Stem(n), pulse: new Stem(n), drums: new Stem(n), peak: new Stem(n) };
  const at = (bar, b) => (bar * 4 + b) * beat, hum = () => (rnd() - 0.5) * 0.008;
  const conf = compose(S, at, beat, hum, bars);
  const lv = { bed: 0.105, pulse: 0.125, drums: 0.15, peak: 0.115 };
  if (variant) delete S.drums;
  for (const k in S) { S[k].hall(conf.size, conf.decay, conf.damp, conf.wet).master(lv[k]); S[k].save(path.join(OUT, `mus_${name}_${k}.wav`), k === 'pulse' || k === 'drums'); }
  if (variant) { console.log(name, bpm, 'bpm', (n / R).toFixed(2) + 's'); return; }
  const h = new Stem(Math.round(3.2 * R)); conf.slam(h); h.hall(conf.size, conf.decay, conf.damp, conf.wet);
  for (let i = 0; i < h.n; i++) { const f = Math.min(1, (h.n - i) / (0.8 * R)); h.l[i] *= f; h.r[i] *= f; } // hall wraps: fade the tail
  h.master(0.2, 0.95).save(path.join(OUT, `mus_${name}_hit.wav`), true);
  console.log(name, bpm, 'bpm', (n / R).toFixed(2) + 's');
}

// Stone: D minor. Low strings bite in 3+3+3+3+2+2, breath on the empty beats, war drums.
world('stone', 96, 16, (S, at, beat, hum, bars) => {
  const s16 = beat / 4, roots = [38, 38, 38, 38, 34, 34, 36, 36, 38, 38, 38, 38, 31, 31, 33, 33]; // D D Bb C D D G A
  const acc = [1, 0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 0, 1, 0, 1, 0], mel = [0, 0, 0, 3, 0, 0, 7, 0, 0, 5, 0, 0, 3, 0, 2, 0];
  for (let b = 0; b < bars; b++) {
    const r = roots[b];
    if (b % 2 === 0) { note(S.bed, 'bSus', r - (r > 36 ? 12 : 0), at(b, 0), { g: 0.8, len: beat * 7.2, a: 0.5, rel: 1.4, lp: 900 }); note(S.bed, 'cSoft', r + 7, at(b, 0), { g: 0.26, len: beat * 7, a: 1.1, rel: 1.6, pan: -0.35, lp: 2200 }); note(S.bed, 'cSoft', r + 12, at(b, 0.5), { g: 0.46, len: beat * 6, a: 1.2, rel: 1.6, pan: 0.35, lp: 2200 }); }
    if (b % 4 === 3) S.bed.breath(at(b, 2), beat * 1.7, 0.34, 1, 0.2, 0.7);
    if (b % 4 === 0) S.bed.breath(at(b, 0), beat * 2.2, 0.38, -1, -0.2, 0.7);
    for (let i = 0; i < 16; i++) {
      const t = at(b, i / 4) + hum(), a = acc[i];
      note(S.pulse, 'cSpic', r + 12 + (a ? mel[i] : 0), t, { g: a ? 0.9 : 0.24, len: 0.15, rel: 0.07, pan: -0.15, send: 0.18 });
      if (a) { note(S.pulse, 'bSpic', r, t, { g: 0.8, len: 0.2, rel: 0.09, pan: 0.1, send: 0.14 }); S.pulse.add(hit(/^LogDrumLo_MedM_v2/), t, { g: 0.22, semi: -4, send: 0.2 }); }
    }
    S.pulse.breath(at(b, 1) , 0.2, 0.5, -1, 0.25); S.pulse.breath(at(b, 3), 0.22, 0.6, -1, -0.25); if (b % 2) S.pulse.breath(at(b, 3.5), 0.2, 0.42, 1, 0.1);
    S.drums.add(BD(b % 4 === 0 ? 7 : 6), at(b, 0), { g: 1, send: 0.3 }); S.drums.add(BD(5), at(b, 1.5), { g: 0.6 }); S.drums.add(BD(6), at(b, 2.25), { g: 0.8 }); if (b % 2) S.drums.add(BD(5), at(b, 3.5), { g: 0.6 });
    for (const [i, g] of [[0, .7], [3, .8], [6, .75], [9, .8], [12, .9], [14, .7]]) S.drums.add(hit(/^Tumba-HitN_v3/), at(b, i / 4) + hum(), { g: g * 0.62, semi: -7, pan: 0.3, send: 0.3 });
    for (const i of [2, 5, 7, 10, 11, 13, 15]) S.drums.add(hit(/^Conga-HitN_v[12]/), at(b, i / 4) + hum(), { g: 0.20 + 0.1 * rnd(), semi: -5, pan: -0.35 });
    for (const i of [4, 12]) S.drums.add('timp-snare_f', at(b, i / 4), { g: 0.42, semi: -4, send: 0.4 });
    if (b % 4 === 3) for (let i = 8; i < 16; i++) S.drums.add(TM(2, 3), at(b, i / 4) + hum(), { g: 0.25 + (i - 8) * 0.07, semi: -2 });
    for (let i = 0; i < 16; i++) note(S.peak, 'vSpic', r + 24 + [0, 7, 3, 7, 0, 8, 3, 7, 0, 7, 5, 7, 3, 7, 2, 7][i], at(b, i / 4) + hum(), { g: acc[i] ? 0.6 : 0.36, len: 0.12, rel: 0.06, pan: 0.25, send: 0.25 });
    if (b % 2 === 0) { note(S.peak, 'cSus', r + 12, at(b, 0), { g: 0.85, len: beat * 1.4, a: 0.02, rel: 0.4, send: 0.4 }); note(S.peak, 'cSus', r + 15, at(b, 1.5), { g: 0.85, len: beat * 1.9, a: 0.02, rel: 0.4 }); note(S.peak, 'cSus', r + 14, at(b, 3.5), { g: 0.8, len: beat * 3.6, a: 0.02, rel: 0.8 }); }
    if (b % 4 === 0) { S.peak.add('cymbal-crash1_mf_rr1', at(b, 0), { g: 0.35, send: 0.3 }); note(S.peak, 'vnTrem', 74, at(b, 0), { g: 0.3, len: beat * 14, a: 2, rel: 1.2, pan: -0.4 }); }
    if (b % 8 === 7) S.peak.add('Timpani1_Roll_v5_rr1_Sum', at(b, 1), { g: 0.7, len: beat * 3, a: beat * 2.6, rel: 0.05 });
  }
  return { size: 1.25, decay: 0.82, damp: 0.42, wet: 0.95, slam: h => { h.add(BD(7), 0, { g: 1 }); h.add(BD(7), 0, { g: 0.9, semi: -7 }); h.add('Timpani1_Hit_v3_rr1_Sum', 0, { g: 0.7 }); h.add('gongHit_mf', 0, { g: 0.35, semi: -5 }); note(h, 'cSus', 38, 0, { g: 0.7, len: 0.9, rel: 0.8 }); note(h, 'bSus', 26, 0, { g: 0.8, len: 1.2, rel: 0.9 }); } };
});

// Sewers: C minor, slow and mechanical. Blows on iron pipes, something large rubbing along the wall, drops.
world('sewer', 84, 16, (S, at, beat, hum, bars) => {
  const roots = [36, 36, 36, 36, 37, 37, 36, 36, 36, 36, 32, 32, 31, 31, 37, 37];
  for (let b = 0; b < bars; b++) {
    const r = roots[b];
    if (b % 2 === 0) { note(S.bed, 'bSus', r - 12, at(b, 0), { g: 0.9, len: beat * 7.4, a: 0.9, rel: 1.5, lp: 420 }); note(S.bed, 'cTrem', r + 6, at(b, 2), { g: 0.16, len: beat * 5, a: 2, rel: 1.4, lp: 900, pan: 0.4 }); }
    if (b % 4 === 1) S.bed.add(hit(/^bassdrum_rub[1-4]/), at(b, 0), { g: 0.55, semi: -5, a: 0.4, rel: 0.8, send: 0.6, pan: rnd() - 0.5 });
    if (b % 8 === 6) S.bed.add('gongscrape_mf', at(b, 0), { g: 0.35, semi: -9, a: 0.3, rel: 1, send: 0.8 });
    if (b % 8 === 2) S.bed.add(hit(/^susCymb1-bow-[13]/), at(b, 1), { g: 0.22, semi: -12, a: 0.6, rel: 1.5, send: 0.7 });
    for (let k = 0; k < 3; k++) S.bed.add('Triangle3-Hit_v1_rr1_Sum', at(b, rnd() * 4), { g: 0.05 + 0.05 * rnd(), semi: -2 + Math.floor(rnd() * 9), len: 0.09, rel: 0.05, pan: rnd() * 1.6 - 0.8, send: 2.2 }); // drops
    for (const [i, d, g] of [[0, 0, 1], [3, 0, .5], [4, 0, .7], [7, 1, .6], [8, 0, .95], [10, 0, .45], [11, 6, .75], [14, 1, .7]]) { note(S.pulse, 'bSpic', r - 12 + d, at(b, i / 4) + hum(), { g, len: 0.24, rel: 0.1, lp: 1500 }); note(S.pulse, 'cSpic', r + d, at(b, i / 4) + hum(), { g: g * 0.6, len: 0.16, rel: 0.08, lp: 2600, pan: -0.2 }); }
    for (const i of [2, 6, 9, 13]) S.pulse.add(hit(/^LogDrumLo_MedM_v[12]/), at(b, i / 4) + hum(), { g: 0.5, semi: -8, pan: 0.4, send: 0.6 });
    S.drums.add(BD(7), at(b, 0), { g: 1, semi: -3 }); S.drums.add(BD(6), at(b, 2.5), { g: 0.85, semi: -3 }); if (b % 2) S.drums.add(BD(5), at(b, 1.75), { g: 0.6, semi: -3 });
    S.drums.add(hit(/^BrakeDrum1_Hammer_v[23]/), at(b, 1), { g: 0.42, semi: -9, pan: -0.3, send: 0.8 }); S.drums.add(hit(/^Anvil_Hit1_v[23]/), at(b, 3), { g: 0.34, semi: -14, pan: 0.3, send: 0.9 });
    for (const i of [2, 7, 10, 15]) S.drums.add(hit(/^BrakeDrum1_Hammer_v1/), at(b, i / 4) + hum(), { g: 0.16, semi: -3, pan: 0.5, send: 0.5 });
    if (b % 4 === 3) for (let i = 10; i < 16; i++) S.drums.add(hit(/^Tumba-HitN_v3/), at(b, i / 4), { g: 0.3 + 0.07 * (i - 10), semi: -10 });
    for (let i = 0; i < 16; i += 2) note(S.peak, 'cSpic', r + 12 + [0, 0, 1, 0, 6, 0, 1, 0][i / 2], at(b, i / 4) + hum(), { g: 0.6, len: 0.15, rel: 0.07, pan: 0.2 });
    if (b % 2 === 0) { note(S.peak, 'cSus', r + 12, at(b, 0), { g: 0.8, len: beat * 2.8, a: 0.03, rel: 0.5 }); note(S.peak, 'cSus', r + 13, at(b, 3), { g: 0.9, len: beat * 4.2, a: 0.03, rel: 0.7 }); }
    if (b % 4 === 0) note(S.peak, 'vnTrem', 73, at(b, 0), { g: 0.28, len: beat * 15, a: 3, rel: 1 });
    if (b % 4 === 2) S.peak.add(hit(/^Anvil_Hit1_v3/), at(b, 0), { g: 0.4, semi: -7, send: 0.9 });
    if (b % 8 === 7) S.peak.add('susCymb1-cresc-Median_v1', at(b, 0), { g: 0.4, len: beat * 4, rel: 0.05, semi: -3 });
  }
  return { size: 1.5, decay: 0.86, damp: 0.30, wet: 1.05, slam: h => { h.add(BD(7), 0, { g: 1, semi: -5 }); h.add('Anvil_Hit1_v3_Sum', 0, { g: 0.55, semi: -14, send: 0.8 }); h.add('BrakeDrum1_Hammer_v3_Sum', 0, { g: 0.5, semi: -11, send: 0.8 }); h.add('gongHit_mf', 0, { g: 0.4, semi: -9 }); note(h, 'bSus', 24, 0, { g: 0.9, len: 1.2, rel: 0.9 }); } };
});

// Sands: D with a flat second. Hand drums never stop, a reed mourns, a flute breaks with breath.
world('sands', 104, 16, (S, at, beat, hum, bars) => {
  const roots = [38, 38, 38, 38, 39, 39, 38, 38, 38, 38, 43, 43, 39, 39, 38, 38];
  const line = [[0, 0, 62, 5], [1, 1.5, 63, 1.4], [1, 3, 66, 1.6], [2, 1, 63, 1], [2, 2, 62, 6], [4, 0, 67, 3.5], [5, 0, 66, 1.4], [5, 1.5, 63, 1], [5, 2.5, 62, 5.5], [8, 0, 69, 4], [9, 0.5, 70, 1], [9, 1.5, 69, 1], [9, 2.5, 67, 5], [12, 0, 66, 2], [12, 2, 67, 1], [12, 3, 66, 1], [13, 0, 63, 3], [13, 3, 62, 8]];
  for (const [b, q, m, len] of line) { note(S.bed, 'reed', m - 12, at(b, q), { g: 0.42, len: beat * len * 0.95, a: 0.12, rel: 0.5, lp: 1900, send: 0.7, pan: -0.15 }); }
  for (const [b, q, m, len] of line.filter((_, i) => i % 3 === 0)) note(S.bed, 'flute', m + 12, at(b, q + 0.5), { g: 0.2, len: beat * len * 0.6, a: 0.1, rel: 0.6, send: 0.9, pan: 0.4 });
  for (let b = 0; b < bars; b++) {
    const r = roots[b];
    if (b % 2 === 0) { note(S.bed, 'bSus', r - 12, at(b, 0), { g: 0.6, len: beat * 7.4, a: 0.6, rel: 1.2, lp: 600 }); note(S.bed, 'cSoft', r + 7, at(b, 0), { g: 0.3, len: beat * 7.4, a: 1.2, rel: 1.4, pan: 0.3, lp: 1800 }); }
    // doum . tek . | tek doum . tek — with finger rolls between
    for (const [i, k] of [[0, 'D'], [2, 'T'], [6, 'T'], [8, 'D'], [12, 'T'], [14, 't'], [15, 't'], [4, 't'], [10, 't']]) {
      const t = at(b, i / 4) + hum();
      if (k === 'D') S.pulse.add(hit(/^Tumba-HitN_v3/), t, { g: 0.95, semi: -4, send: 0.2 }); else if (k === 'T') S.pulse.add(hit(/^Quinto-HitN_v3/), t, { g: 0.6, semi: 3, pan: 0.25, send: 0.25 }); else S.pulse.add(hit(/^Quinto-Tap1/), t, { g: 0.4, semi: 4, pan: 0.35, send: 0.25 });
    }
    for (const i of [1, 3, 5, 7, 9, 11, 13]) if (rnd() < 0.7) S.pulse.add(hit(/^Conga-Tap1/), at(b, i / 4) + hum(), { g: 0.22, semi: 5, pan: -0.4 });
    for (const [i, d] of [[0, 0], [6, 1], [8, 0], [14, -2]]) note(S.pulse, 'bSpic', r - 12 + d, at(b, i / 4), { g: 0.7, len: 0.25, rel: 0.1, lp: 1400 });
    if (b % 2) S.pulse.breath(at(b, 3), 0.25, 0.4, -1, 0.3);
    S.drums.add(BD(b % 2 ? 6 : 7), at(b, 0), { g: 1 }); S.drums.add(BD(6), at(b, 1.5), { g: 0.7 }); S.drums.add(BD(6), at(b, 2), { g: 0.8 }); S.drums.add(BD(5), at(b, 3.5), { g: 0.55 });
    for (let i = 0; i < 16; i++) S.drums.add(hit(i % 4 === 0 ? /^Tamb1-Hit_v1/ : /^Tamb1-Shake/), at(b, i / 4) + hum(), { g: i % 4 === 2 ? 0.3 : 0.15, pan: 0.45, hp: 2000 });
    for (const i of [3, 6, 11, 14]) S.drums.add(hit(/^Tumba-HitN_v3/), at(b, i / 4) + hum(), { g: 0.5, semi: -9, pan: -0.3, send: 0.35 });
    if (b % 4 === 3) for (let i = 8; i < 16; i++) S.drums.add(hit(/^Conga-HitN_v3/), at(b, i / 4), { g: 0.25 + 0.06 * (i - 8), semi: -3 });
    for (let i = 0; i < 16; i++) note(S.peak, i % 8 < 4 ? 'cSpic' : 'vSpic', r + 12 + [0, 1, 4, 1, 0, 1, 5, 4, 7, 5, 4, 1, 4, 1, 0, 1][i] + (i % 8 < 4 ? 0 : 12), at(b, i / 4) + hum(), { g: i % 4 ? 0.42 : 0.7, len: 0.13, rel: 0.06, pan: i % 2 ? 0.25 : -0.25 });
    if (b % 4 === 0) { note(S.peak, 'vnTrem', 74, at(b, 0), { g: 0.3, len: beat * 7, a: 1.5, rel: 1 }); note(S.peak, 'vnTrem', 75, at(b + 2, 0), { g: 0.34, len: beat * 7, a: 1, rel: 1 }); S.peak.add('cymbal-crash1_mf_rr1', at(b, 0), { g: 0.3 }); }
    if (b % 2 === 1) note(S.peak, 'flute', [86, 87, 86, 91, 87, 86, 87, 86][(b - 1) / 2], at(b, 2), { g: 0.4, len: beat * 1.6, a: 0.02, rel: 0.3, send: 0.6, pan: 0.3 });
  }
  return { size: 1.05, decay: 0.76, damp: 0.5, wet: 0.8, slam: h => { h.add(BD(7), 0, { g: 1 }); h.add(hit(/^Tumba-HitN_v3/), 0, { g: 0.8, semi: -12 }); h.add('gongHit_mf', 0, { g: 0.45, semi: -2 }); note(h, 'bSus', 26, 0, { g: 0.8, len: 1, rel: 0.9 }); h.add('Tamb1-Hit_v2_rr1_Sum', 0, { g: 0.3 }); } };
});

// Clockwork: A minor at 120, a tick on every beat. Tower bells, anvils, and a string figure that turns like a gear.
world('clock', 120, 16, (S, at, beat, hum, bars) => {
  const roots = [33, 33, 33, 33, 29, 29, 28, 28, 33, 33, 33, 33, 38, 38, 28, 28];
  const gear = [0, 7, 12, 7, 3, 7, 12, 7, 0, 8, 12, 8, 3, 8, 11, 8], acc = [1, 0, 0, 1, 0, 0, 1, 0, 1, 0, 0, 1, 0, 0, 1, 0];
  for (let b = 0; b < bars; b++) {
    const r = roots[b], third = r === 28 ? 4 : r === 29 ? 4 : 3;
    if (b % 2 === 0) { note(S.bed, 'bSus', r, at(b, 0), { g: 0.8, len: beat * 7.4, a: 0.5, rel: 1.2, lp: 700 }); note(S.bed, 'cSoft', r + 12, at(b, 0.5), { g: 0.4, len: beat * 7, a: 1, rel: 1.4, pan: -0.3, lp: 2000 }); note(S.bed, 'cSoft', r + 12 + third, at(b, 2), { g: 0.26, len: beat * 5.4, a: 1.4, rel: 1.4, pan: 0.35, lp: 2200 }); }
    for (let i = 0; i < 4; i++) S.bed.add(hit(/^Claves1_Hit/), at(b, i), { g: i % 2 ? 0.10 : 0.15, semi: i % 2 ? -11 : -7, pan: i % 2 ? 0.35 : -0.35, send: 0.7 }); // tick, tock
    if (b % 4 === 0) S.bed.add('TB_hit_G4_v4_rr1', at(b, 0), { g: 0.34, semi: -10, send: 0.8, pan: 0.15 });
    if (b % 8 === 6) S.bed.add('TB_hit_C5_v4_rr1', at(b, 2), { g: 0.2, semi: -13, send: 1, pan: -0.3 });
    if (b % 8 === 3) S.bed.add('Ratchet1-Slow_v1_rr1_Sum', at(b, 2), { g: 0.16, semi: -5, len: beat * 2, rel: 0.2, send: 0.6, pan: 0.5 });
    for (let i = 0; i < 16; i++) {
      const t = at(b, i / 4) + hum(), a = acc[i];
      note(S.pulse, 'cSpic', r + 12 + (gear[i] === 3 ? third : gear[i]), t, { g: a ? 0.85 : 0.4, len: 0.12, rel: 0.06, pan: -0.2, send: 0.16 });
      if (a) note(S.pulse, 'bSpic', r, t, { g: 0.75, len: 0.16, rel: 0.08, send: 0.14 });
      if (i % 2 === 0) S.pulse.add(hit(/^LogDrumLo_MedM_v[12]/), t, { g: i % 4 ? 0.22 : 0.4, semi: i % 4 ? -1 : -5, pan: 0.3, send: 0.3 });
    }
    S.drums.add(BD(b % 4 === 0 ? 7 : 6), at(b, 0), { g: 1 }); S.drums.add(BD(5), at(b, 0.75), { g: 0.6 }); S.drums.add(BD(6), at(b, 2), { g: 0.9 }); S.drums.add(BD(5), at(b, 2.75), { g: 0.65 }); if (b % 2) S.drums.add(BD(5), at(b, 3.5), { g: 0.6 });
    for (const q of [1, 3]) { S.drums.add(hit(/^Anvil_Hit1_v[23]/), at(b, q), { g: 0.3, semi: -10, pan: 0.25, send: 0.6 }); S.drums.add('timp-snare_f', at(b, q), { g: 0.4, semi: -3, send: 0.35 }); }
    for (const i of [2, 5, 7, 10, 13, 15]) S.drums.add(hit(/^BrakeDrum1_Hammer_v[12]/), at(b, i / 4) + hum(), { g: 0.15, semi: 2, pan: -0.45, send: 0.3 });
    for (const i of [3, 6, 11, 14]) S.drums.add(hit(/^Tumba-HitN_v3/), at(b, i / 4) + hum(), { g: 0.55, semi: -8, pan: -0.2, send: 0.3 });
    if (b % 4 === 3) for (let i = 8; i < 16; i++) S.drums.add(TM(2, 3), at(b, i / 4), { g: 0.25 + (i - 8) * 0.07, semi: -4 });
    for (let i = 0; i < 16; i++) note(S.peak, 'vSpic', r + 24 + (gear[(i + 4) % 16] === 3 ? third : gear[(i + 4) % 16]), at(b, i / 4) + hum(), { g: acc[i] ? 0.62 : 0.38, len: 0.1, rel: 0.06, pan: 0.25 });
    if (b % 2 === 0) { note(S.peak, 'cSus', r + 12, at(b, 0), { g: 0.9, len: beat * 2.8, a: 0.02, rel: 0.4 }); note(S.peak, 'cSus', r + 12 + third, at(b, 3), { g: 0.85, len: beat * 2.8, a: 0.02, rel: 0.4 }); note(S.peak, 'cSus', r + 19, at(b, 6), { g: 0.85, len: beat * 1.9, a: 0.02, rel: 0.5 }); }
    if (b % 4 === 0) { S.peak.add('TB_hit_G4_v4_rr1', at(b, 0), { g: 0.4, semi: 2, send: 0.6 }); S.peak.add('cymbal-crash1_mf_rr1', at(b, 0), { g: 0.3 }); }
    if (b % 8 === 7) S.peak.add('Timpani1_Roll_v5_rr1_Sum', at(b, 0), { g: 0.7, len: beat * 4, a: beat * 3.4, rel: 0.05 });
  }
  if (!fs.existsSync(path.join(OUT, '..', 'clank.wav')) || ONLY) {
    const c = new Stem(Math.round(1.6 * R)); c.add('Anvil_Hit1_v3_Sum', 0, { g: 0.5, semi: -16, send: 0.5 }); c.add('BrakeDrum1_Hammer_v3_Sum', 0, { g: 0.6, semi: -13, send: 0.5 }); c.add(BD(6), 0, { g: 0.9, semi: -2, send: 0.2 }); c.hall(1, 0.7, 0.5, 0.6);
    const k = new Stem(Math.round(2.0 * R)); k.add('Ratchet1-Crank_v1_rr1_Sum', 0, { g: 0.8, semi: -7, len: 1.7, rel: 0.2, send: 0.3 }); k.hall(1, 0.7, 0.5, 0.6);
    for (const s of [c, k]) for (let i = 0; i < s.n; i++) { const f = Math.min(1, (s.n - i) / (0.5 * R)); s.l[i] *= f; s.r[i] *= f; }
    c.master(0.2, 0.95).save(path.join(OUT, '..', 'clank.wav'), true); k.master(0.12, 0.8).save(path.join(OUT, '..', 'ratchet.wav'), true);
  }
  return { size: 1.35, decay: 0.83, damp: 0.34, wet: 0.95, slam: h => { h.add(BD(7), 0, { g: 1 }); h.add('TB_hit_G4_v4_rr1', 0, { g: 0.55, semi: -22, send: 0.7 }); h.add('Anvil_Hit1_v3_Sum', 0, { g: 0.4, semi: -10, send: 0.6 }); h.add('gongHit_mf', 0, { g: 0.3, semi: -7 }); note(h, 'bSus', 33, 0, { g: 0.8, len: 1, rel: 0.9 }); } };
});

// ── second pieces ─────────────────────────────────────────────────────────
// Stone B: the hunted one. Cellos run in threes against the bar, a bassoon calls from below, breath on every turn.
world('stone', 96, 16, (S, at, beat, hum, bars) => {
  const roots = [38, 38, 36, 36, 34, 34, 33, 33, 38, 38, 41, 41, 43, 43, 33, 33], minor = { 38: 1, 43: 1 };
  const call = [[0, 1, 50, 2.6], [1, 0, 53, 1.8], [1, 2, 52, 5], [4, 1, 50, 2.6], [5, 0, 46, 1.8], [5, 2, 45, 6], [8, 1, 50, 2.6], [9, 0, 57, 1.8], [9, 2, 53, 5], [12, 1, 55, 2.6], [13, 0, 53, 1.8], [13, 2, 52, 7]];
  for (const [b, q, m, len] of call) note(S.bed, 'reed', m, at(b, q), { g: 0.36, len: beat * len * 0.95, a: 0.14, rel: 0.6, lp: 1500, send: 0.9, pan: 0.2 });
  for (let b = 0; b < bars; b++) {
    const r = roots[b], th = minor[r] ? 3 : 4;
    if (b % 2 === 0) { note(S.bed, 'bSus', r - (r > 36 ? 12 : 0), at(b, 0), { g: 0.8, len: beat * 7.4, a: 0.7, rel: 1.4, lp: 700 }); note(S.bed, 'cSoft', r + 12, at(b, 0), { g: 0.4, len: beat * 7, a: 1.4, rel: 1.6, pan: -0.35, lp: 2000 }); note(S.bed, 'cSoft', r + 12 + th, at(b, 4), { g: 0.3, len: beat * 3.4, a: 1.2, rel: 1.4, pan: 0.35, lp: 2000 }); }
    if (b % 4 === 2) S.bed.breath(at(b, 0), beat * 2, 0.34, 1, -0.3, 0.8); if (b % 4 === 3) S.bed.breath(at(b, 0), beat * 2.4, 0.36, -1, 0.3, 0.8);
    for (let i = 0; i < 16; i++) {
      const t = at(b, i / 4) + hum(), a = i < 12 ? i % 3 === 0 : i % 2 === 0;
      const m = i < 12 ? [0, 12, 7][i % 3] : [0, 7, 12, 7 + (b % 2)][i - 12];
      note(S.pulse, 'cSpic', r + 12 + (a && i === 9 ? th : m), t, { g: a ? 0.9 : 0.36, len: 0.14, rel: 0.07, pan: 0.15, send: 0.18 });
      if (a) note(S.pulse, 'bSpic', r, t, { g: 0.8, len: 0.18, rel: 0.09, pan: -0.1, send: 0.14 });
      if (i % 4 === 2) S.pulse.add(hit(/^LogDrumLo_MedM_v[12]/), t, { g: 0.3, semi: -2, pan: -0.35, send: 0.4 });
    }
    S.pulse.breath(at(b, 1.5), 0.18, 0.5, 1, -0.25); S.pulse.breath(at(b, 2.5), 0.26, 0.6, -1, 0.25);
    for (let i = 0; i < 16; i++) note(S.peak, 'vSpic', r + 24 + (i < 12 ? [12, 7, th][i % 3] : [12, 7, th, 0][i - 12]), at(b, i / 4) + hum(), { g: i % 3 ? 0.36 : 0.62, len: 0.12, rel: 0.06, pan: -0.25, send: 0.25 });
    note(S.peak, 'cSus', r + 12 + (b % 2 ? th : 7), at(b, 0), { g: 0.85, len: beat * 2.3, a: 0.02, rel: 0.4, send: 0.4 }); note(S.peak, 'cSus', r + 12, at(b, 2.25), { g: 0.85, len: beat * 1.6, a: 0.02, rel: 0.4 });
    if (b % 4 === 0) { S.peak.add('cymbal-crash1_mf_rr1', at(b, 0), { g: 0.32, send: 0.3 }); note(S.peak, 'vnTrem', b === 12 ? 74 : 69, at(b, 0), { g: 0.3, len: beat * 14, a: 2.4, rel: 1.2, pan: 0.4 }); }
    if (b % 8 === 7) S.peak.add('Timpani1_Roll_v5_rr1_Sum', at(b, 1), { g: 0.7, len: beat * 3, a: beat * 2.6, rel: 0.05 });
  }
  return { size: 1.25, decay: 0.82, damp: 0.42, wet: 0.95 };
}, 'b');

// Sewers B: a heart under water. Two soft knocks, a long wait, and something answering from the next pipe.
world('sewer', 84, 16, (S, at, beat, hum, bars) => {
  const roots = [36, 36, 36, 36, 34, 34, 36, 36, 36, 36, 37, 37, 32, 32, 31, 31];
  for (let b = 0; b < bars; b++) {
    const r = roots[b];
    if (b % 2 === 0) { note(S.bed, 'bSus', r - 12, at(b, 0), { g: 0.9, len: beat * 7.4, a: 1.1, rel: 1.5, lp: 380 }); note(S.bed, 'cSoft', r + 7, at(b, 2), { g: 0.22, len: beat * 5.2, a: 1.8, rel: 1.6, lp: 900, pan: -0.4 }); }
    if (b % 4 === 0) S.bed.add(hit(/^susCymb1-bow-[13]/), at(b, 2), { g: 0.2, semi: -17, a: 0.8, rel: 1.6, send: 0.9, pan: 0.5 });
    if (b % 4 === 3) S.bed.add(hit(/^BrakeDrum1_Hammer_v1/), at(b, 1.5), { g: 0.12, semi: -16, send: 1.8, pan: 0.6 }), S.bed.add(hit(/^BrakeDrum1_Hammer_v1/), at(b, 3), { g: 0.09, semi: -19, send: 2, pan: -0.7 }); // the answer
    if (b % 8 === 5) S.bed.add(hit(/^bassdrum_rub[1-4]/), at(b, 0), { g: 0.5, semi: -8, a: 0.5, rel: 1, send: 0.8 });
    for (let k = 0; k < 2; k++) S.bed.add('Triangle3-Hit_v1_rr1_Sum', at(b, rnd() * 4), { g: 0.05 + 0.05 * rnd(), semi: -6 + Math.floor(rnd() * 9), len: 0.09, rel: 0.05, pan: rnd() * 1.6 - 0.8, send: 2.4 });
    for (const [i, g, v] of [[0, 1, 5], [1, 0.6, 5], [10, 0.9, 5], [11, 0.5, 5]]) S.pulse.add(BD(v), at(b, i / 4), { g: g * 0.8, semi: -8, lp: 420, send: 0.3 }); // the heart
    for (const [i, d, g] of [[0, 0, .9], [2, 0, .4], [4, 6, .55], [6, 0, .4], [8, 0, .8], [10, 1, .6], [12, 0, .4], [13, -1, .6], [15, 1, .45]]) { note(S.pulse, 'bSpic', r - 12 + d, at(b, i / 4) + hum(), { g, len: 0.22, rel: 0.1, lp: 1300 }); if (i % 4 === 0) note(S.pulse, 'cSpic', r + d, at(b, i / 4) + hum(), { g: g * 0.55, len: 0.15, rel: 0.08, lp: 2200, pan: 0.25 }); }
    for (const i of [5, 7, 14]) S.pulse.add(hit(/^LogDrumLo_MedM_v[12]/), at(b, i / 4) + hum(), { g: 0.45, semi: -11, pan: -0.45, send: 0.8 });
    for (let i = 0; i < 16; i++) if (i % 4 !== 3) note(S.peak, 'cSpic', r + 12 + [0, 1, 0, 0, 6, 7, 6, 0, 0, 1, 0, 0, 7, 6, 1, 0][i], at(b, i / 4) + hum(), { g: i % 4 ? 0.36 : 0.62, len: 0.12, rel: 0.07, pan: -0.2 });
    if (b % 2 === 0) { note(S.peak, 'cSus', r + 12, at(b, 0), { g: 0.85, len: beat * 1.8, a: 0.03, rel: 0.5 }); note(S.peak, 'cSus', r + 18, at(b, 2), { g: 0.8, len: beat * 1.8, a: 0.03, rel: 0.5 }); note(S.peak, 'cSus', r + 13, at(b, 4), { g: 0.9, len: beat * 3.4, a: 0.03, rel: 0.7 }); }
    if (b % 4 === 0) note(S.peak, 'vnTrem', b % 8 ? 72 : 73, at(b, 0), { g: 0.28, len: beat * 14, a: 3, rel: 1 });
    if (b % 4 === 2) S.peak.add(hit(/^BrakeDrum1_Hammer_v3/), at(b, 0), { g: 0.4, semi: -12, send: 0.9 });
    if (b % 8 === 7) S.peak.add('susCymb1-cresc-Median_v1', at(b, 0), { g: 0.4, len: beat * 4, rel: 0.05, semi: -5 });
  }
  return { size: 1.5, decay: 0.86, damp: 0.30, wet: 1.05 };
}, 'b');

// Sands B: a flute at noon. The drum limps, the shadow of the tune walks an octave below it.
world('sands', 104, 16, (S, at, beat, hum, bars) => {
  const roots = [38, 38, 38, 38, 43, 43, 38, 38, 39, 39, 39, 39, 36, 36, 38, 38];
  const line = [[0, 2, 74, 1.4], [0, 3.5, 75, 0.7], [1, 0.5, 74, 5], [3, 0, 78, 0.9], [3, 1, 75, 0.9], [3, 2, 74, 1.8], [4, 2, 79, 2.6], [5, 1, 78, 1], [5, 2, 75, 1], [5, 3, 74, 5], [8, 1, 75, 1.8], [8, 3, 79, 1], [9, 0, 78, 4], [10, 2, 75, 1], [10, 3, 74, 4], [12, 1, 72, 2], [12, 3, 75, 1], [13, 0, 74, 9]];
  for (const [b, q, m, len] of line) { note(S.bed, 'flute', m, at(b, q), { g: 0.3, len: beat * len * 0.95, a: 0.08, rel: 0.5, send: 0.9, pan: 0.25 }); if (len > 1.5) note(S.bed, 'reed', m - 24, at(b, q + 0.25), { g: 0.26, len: beat * len * 0.8, a: 0.2, rel: 0.7, lp: 1300, send: 0.8, pan: -0.3 }); }
  for (let b = 0; b < bars; b++) {
    const r = roots[b];
    if (b % 2 === 0) { note(S.bed, 'bSus', r - 12, at(b, 0), { g: 0.6, len: beat * 7.4, a: 0.7, rel: 1.2, lp: 560 }); note(S.bed, 'cTrem', r + 12, at(b, 1), { g: 0.12, len: beat * 6, a: 2, rel: 1.4, lp: 1500, pan: 0.35 }); }
    for (const [i, k] of [[0, 'D'], [3, 'T'], [6, 'D'], [8, 'D'], [10, 'T'], [12, 'T'], [2, 't'], [5, 't'], [9, 't'], [13, 't'], [14, 't']]) {
      const t = at(b, i / 4) + hum();
      if (k === 'D') S.pulse.add(hit(/^Tumba-HitN_v3/), t, { g: i ? 0.75 : 1, semi: -6, send: 0.2 }); else if (k === 'T') S.pulse.add(hit(/^Quinto-HitN_v3/), t, { g: 0.6, semi: 1, pan: -0.25, send: 0.25 }); else S.pulse.add(hit(/^Quinto-Tap1/), t, { g: 0.36, semi: 2, pan: -0.35, send: 0.25 });
    }
    for (let i = 1; i < 16; i += 2) if (rnd() < 0.55) S.pulse.add(hit(/^Conga-Tap1/), at(b, i / 4) + hum(), { g: 0.2, semi: 7, pan: 0.4 });
    for (const [i, d] of [[0, 0], [3, 0], [6, 1], [8, 0], [12, 4], [14, 1]]) note(S.pulse, i % 4 ? 'cSpic' : 'bSpic', r - (i % 4 ? 0 : 12) + d, at(b, i / 4), { g: 0.62, len: 0.2, rel: 0.1, lp: 1700 });
    if (b % 4 === 3) S.pulse.breath(at(b, 2.5), 0.3, 0.45, -1, -0.3);
    for (let i = 0; i < 16; i++) note(S.peak, 'vSpic', r + 24 + [0, 4, 5, 4, 7, 5, 4, 1, 0, 1, 4, 5, 4, 1, 0, -2][i], at(b, i / 4) + hum(), { g: i % 4 ? 0.4 : 0.66, len: 0.12, rel: 0.06, pan: i % 2 ? -0.25 : 0.25 });
    if (b % 2 === 0) { note(S.peak, 'cSus', r + 12, at(b, 0), { g: 0.85, len: beat * 1.4, a: 0.02, rel: 0.4 }); note(S.peak, 'cSus', r + 16, at(b, 1.5), { g: 0.8, len: beat * 2.4, a: 0.02, rel: 0.4 }); note(S.peak, 'cSus', r + 13, at(b, 4), { g: 0.85, len: beat * 3.4, a: 0.02, rel: 0.6 }); }
    if (b % 4 === 0) { note(S.peak, 'vnTrem', 74, at(b, 0), { g: 0.3, len: beat * 14, a: 2, rel: 1 }); S.peak.add('cymbal-crash1_mf_rr1', at(b, 0), { g: 0.3 }); }
  }
  return { size: 1.05, decay: 0.76, damp: 0.5, wet: 0.8 };
}, 'b');

// Clockwork B: three gears of different size. The figure takes six teeth, the bar has sixteen; the tower sings above.
world('clock', 120, 16, (S, at, beat, hum, bars) => {
  const roots = [33, 33, 28, 28, 29, 29, 28, 28, 33, 33, 38, 38, 29, 29, 28, 28], minor = { 33: 1, 38: 1 };
  const bell = [[0, 0, 57], [1, 0, 64], [2, 0, 59], [3, 2, 56], [4, 0, 60], [5, 0, 65], [6, 0, 64], [7, 2, 59], [8, 0, 57], [9, 0, 60], [10, 0, 65], [11, 2, 62], [12, 0, 60], [13, 0, 57], [14, 0, 59], [15, 0, 56]];
  for (const [b, q, m] of bell) S.bed.add('TB_hit_G4_v4_rr1', at(b, q), { g: 0.24, semi: m - 67, send: 0.9, pan: b % 2 ? -0.25 : 0.25 });
  for (let b = 0; b < bars; b++) {
    const r = roots[b], th = minor[r] ? 3 : 4, fig = [0, 7, 12, 12 + th, 12, 7];
    if (b % 2 === 0) { note(S.bed, 'bSus', r, at(b, 0), { g: 0.8, len: beat * 7.4, a: 0.6, rel: 1.2, lp: 600 }); note(S.bed, 'cSoft', r + 19, at(b, 0.5), { g: 0.32, len: beat * 7, a: 1.2, rel: 1.4, pan: 0.3, lp: 2000 }); }
    for (let i = 0; i < 8; i++) S.bed.add(hit(/^Claves1_Hit/), at(b, i / 2), { g: i % 4 === 0 ? 0.14 : i % 2 ? 0.05 : 0.09, semi: i % 4 === 0 ? -9 : i % 2 ? -3 : -12, pan: i % 2 ? 0.5 : -0.3, send: 0.7 });
    if (b % 8 === 7) S.bed.add('Ratchet1-Slow_v1_rr1_Sum', at(b, 1), { g: 0.16, semi: -7, len: beat * 2.5, rel: 0.2, send: 0.6, pan: -0.5 });
    for (let i = 0; i < 16; i++) {
      const t = at(b, i / 4) + hum(), n = (b % 2) * 16 + i, big = n % 6 === 0;
      note(S.pulse, 'cSpic', r + 12 + fig[n % 6], t, { g: big ? 0.88 : i % 4 === 0 ? 0.6 : 0.36, len: 0.12, rel: 0.06, pan: 0.2, send: 0.16 });
      if ([0, 3, 8, 11].includes(i)) note(S.pulse, 'bSpic', r, t, { g: 0.8, len: 0.16, rel: 0.08, send: 0.14 });
      if (i % 4 === 2) S.pulse.add(hit(/^LogDrumLo_MedM_v[12]/), t, { g: 0.4, semi: 0, pan: -0.3, send: 0.3 }); if (i === 7 || i === 15) S.pulse.add(hit(/^BrakeDrum1_Hammer_v1/), t, { g: 0.14, semi: 1, pan: 0.45, send: 0.3 });
    }
    for (let i = 0; i < 16; i++) note(S.peak, 'vSpic', r + 24 + [12, 7, th, 0][i % 4], at(b, i / 4) + hum(), { g: i % 4 ? 0.4 : 0.64, len: 0.1, rel: 0.06, pan: -0.25 });
    note(S.peak, 'cSus', r + 12 + [0, 7, th, 7][b % 4], at(b, 0), { g: 0.88, len: beat * 1.8, a: 0.02, rel: 0.4 }); note(S.peak, 'cSus', r + 12 + [th, th, 0, 0][b % 4], at(b, 2), { g: 0.86, len: beat * 1.8, a: 0.02, rel: 0.4 });
    if (b % 2 === 0) S.peak.add('TB_hit_G4_v4_rr1', at(b, 0), { g: 0.36, semi: { 33: 2, 28: -3, 29: -2, 38: -5 }[r], send: 0.6 });
    if (b % 4 === 0) S.peak.add('cymbal-crash1_mf_rr1', at(b, 0), { g: 0.3 });
    if (b % 8 === 7) S.peak.add('Timpani1_Roll_v5_rr1_Sum', at(b, 0), { g: 0.7, len: beat * 4, a: beat * 3.4, rel: 0.05 });
  }
  return { size: 1.35, decay: 0.83, damp: 0.34, wet: 0.95 };
}, 'b');
