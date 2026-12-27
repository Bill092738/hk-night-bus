// The plan of a street: houses, road, and what stands along it. North is where the bus sets off to.
import { h } from "./base.js";

export const Colours = { stop: "#d33", major: "#d33", left: "#a50", right: "#a50", signals: "#a50", side: "#a50", flyover: "#a50", footbridge: "#777", trunk: "#26c", expressway: "#26c", wideend: "#26c", roundabout: "#283", interchange: "#26c", tunnel: "#555", tunnelend: "#555", walled: "#777", convenience: "#c60", ramen: "#c60", izakaya: "#c60", bakery: "#c60", stairs: "#83a", crossing: "#b0a", taxi: "#b0a", works: "#b0a", dark: "#b0a" };

/** on.pick(place) on.ground(s, x) with metres along the street and right of its middle. */
export class StreetMap {
  constructor(on = {}) {
    this.on = on; this.canvas = h("canvas", { className: "map" }); this.places = []; this.extra = []; this.view = null; this.current = null;
    new ResizeObserver(() => this.draw()).observe(this.canvas);
    let from = null, moved = 0;
    this.canvas.onpointerdown = e => { from = [e.clientX, e.clientY]; moved = 0; this.canvas.setPointerCapture(e.pointerId); };
    this.canvas.onpointermove = e => { if (!from || !this.view) return; const dx = e.clientX - from[0], dy = e.clientY - from[1]; moved += Math.abs(dx) + Math.abs(dy); this.view.x -= dx / this.view.k; this.view.z -= dy / this.view.k; from = [e.clientX, e.clientY]; this.draw(); };
    this.canvas.onpointerup = e => { from = null; if (moved < 5) this.click(e); };
    this.canvas.onwheel = e => { if (!this.view) return; e.preventDefault(); const p = this.world(e), k = Math.min(30, Math.max(.05, this.view.k * Math.exp(-e.deltaY * .0015))); this.view.x = p[0] - (p[0] - this.view.x) * this.view.k / k; this.view.z = p[1] - (p[1] - this.view.z) * this.view.k / k; this.view.k = k; this.draw(); };
  }
  /** street: what the server describes. keep: leave the view where it is. */
  set(street, keep = false) {
    this.street = street; this.places = street?.places ?? []; if (!keep) { this.view = null; this.current = null; }
    this.draw();
  }
  fit() {
    const p = this.street.path, c = this.canvas; let x0 = 1e9, x1 = -1e9, z0 = 1e9, z1 = -1e9;
    for (let i = 0; i < p.length; i += 4) { x0 = Math.min(x0, p[i]); x1 = Math.max(x1, p[i]); z0 = Math.min(z0, p[i + 1]); z1 = Math.max(z1, p[i + 1]); }
    this.view = { x: (x0 + x1) / 2, z: (z0 + z1) / 2, k: Math.min(c.clientWidth / (x1 - x0 + 160), c.clientHeight / (z1 - z0 + 160)) };
  }
  at(s, x = 0) { const p = this.street.path, i = Math.max(0, Math.min(p.length / 4 - 1, s / 2)), a = Math.floor(i), b = Math.min(p.length / 4 - 1, a + 1), t = i - a, q = n => p[a * 4 + n] * (1 - t) + p[b * 4 + n] * t; return [q(0) - q(3) * x, q(1) + q(2) * x]; }
  world(e) { const r = this.canvas.getBoundingClientRect(); return [this.view.x + (e.clientX - r.left - r.width / 2) / this.view.k, this.view.z + (e.clientY - r.top - r.height / 2) / this.view.k]; }
  go(s) { if (!this.street?.path) return; if (!this.view) this.fit(); const [x, z] = this.at(s); this.view = { x, z, k: Math.max(this.view.k, 3) }; this.current = s; this.draw(); }
  click(e) {
    if (!this.view) return;
    const [x, z] = this.world(e), near = 9 / this.view.k; let best = null, bd = near * near;
    for (const p of [...this.places, ...this.extra]) { const d = (p.x - x) ** 2 + (p.z - z) ** 2; if (d <= bd) [best, bd] = [p, d]; }
    if (best && this.on.pick) { this.on.pick(best); return; }
    if (!this.on.ground) return;
    const q = this.street.path; let s = 0; bd = 1e9;
    for (let i = 0; i < q.length / 4; i++) { const d = (q[i * 4] - x) ** 2 + (q[i * 4 + 1] - z) ** 2; if (d < bd) [s, bd] = [i, d]; }
    const f = [q[s * 4 + 2], q[s * 4 + 3]], dx = x - q[s * 4], dz = z - q[s * 4 + 1];
    if (bd < 900) this.on.ground(s * 2 + dx * f[0] + dz * f[1], -dx * f[1] + dz * f[0]);
  }
  draw() {
    const c = this.canvas, w = c.clientWidth, hh = c.clientHeight, dpr = devicePixelRatio; if (!w || !hh) return;
    if (c.width !== Math.round(w * dpr) || c.height !== Math.round(hh * dpr)) { c.width = Math.round(w * dpr); c.height = Math.round(hh * dpr); }
    const g = c.getContext("2d"); g.setTransform(1, 0, 0, 1, 0, 0); g.clearRect(0, 0, c.width, c.height);
    if (!this.street?.path) return;
    if (!this.view) this.fit();
    const dark = matchMedia("(prefers-color-scheme: dark)").matches, { x, z, k } = this.view, ink = dark ? "#e4e4e6" : "#1c1c1e";
    g.setTransform(k * dpr, 0, 0, k * dpr, (w / 2 - x * k) * dpr, (hh / 2 - z * k) * dpr);
    const b = this.street.houses; g.fillStyle = dark ? "#3a3b40" : "#d5d5da"; g.beginPath();
    for (let i = 0; i < b.length; i += 8) { g.moveTo(b[i], b[i + 1]); for (let j = 2; j < 8; j += 2) g.lineTo(b[i + j], b[i + j + 1]); g.closePath(); }
    g.fill();
    // The road, wider where it is a wide one.
    g.strokeStyle = dark ? "#77787e" : "#96969c"; g.lineWidth = 4.5; g.lineJoin = "round"; g.beginPath();
    const p = this.street.path; for (let i = 0; i < p.length; i += 4) i ? g.lineTo(p[i], p[i + 1]) : g.moveTo(p[i], p[i + 1]); g.stroke();
    if (this.street.wide) { const v = this.street.wide, l = [], r = []; for (let i = 0; i < v.length; i += 3) { l.push(this.at(v[i], v[i + 1])); r.push(this.at(v[i], v[i + 2])); } g.fillStyle = g.strokeStyle; g.beginPath(); [...l, ...r.reverse()].forEach((q, i) => i ? g.lineTo(...q) : g.moveTo(...q)); g.fill(); }
    g.strokeStyle = "#e0a030"; g.lineWidth = Math.max(.8, 1.4 / k); g.beginPath(); for (let i = 0; i < p.length; i += 4) i ? g.lineTo(p[i], p[i + 1]) : g.moveTo(p[i], p[i + 1]); g.stroke();
    g.setTransform(dpr, 0, 0, dpr, 0, 0); g.font = "11px system-ui, sans-serif"; g.textBaseline = "middle";
    const at = q => [(q.x - x) * k + w / 2, (q.z - z) * k + hh / 2];
    const taken = [], first = q => q.on ? 0 : /stop|major|person/.test(q.kind) ? 1 : 2;
    for (const q of [...this.places, ...this.extra].sort((p, q) => first(p) - first(q))) {
      const [a, d] = at(q); if (a < -20 || d < -20 || a > w + 20 || d > hh + 20) continue;
      g.fillStyle = q.colour ?? Colours[q.kind] ?? "#777"; g.beginPath(); g.arc(a, d, q.on ? 7 : 4.5, 0, 7); g.fill();
      // Names of small things only from near by, and never over another name.
      const small = /stairs|convenience|ramen|izakaya|bakery/.test(q.kind); if (!q.words || small && !q.on && k < 2.5) continue;
      const wide = g.measureText(q.words).width, box = [a + 8, d - 7, a + 10 + wide, d + 7]; if (!q.on && taken.some(t => t[0] < box[2] && t[2] > box[0] && t[1] < box[3] && t[3] > box[1])) continue;
      taken.push(box); g.fillStyle = ink; g.fillText(q.words, a + 8, d);
    }
    if (this.current != null) { const [a, d] = at({ x: this.at(this.current)[0], z: this.at(this.current)[1] }); g.strokeStyle = "#e33"; g.lineWidth = 2; g.beginPath(); g.arc(a, d, 12, 0, 7); g.stroke(); }
  }
}
