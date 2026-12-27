// Shows the models of the game in one small WebGL picture: enough to recognise them and to see what is wrong. Not the game's light.
const VS = `attribute vec3 p,n; attribute vec2 u; uniform mat4 m; varying vec3 vn; varying vec2 vu; void main(){ gl_Position=m*vec4(p,1.); vn=n; vu=u; }`;
const FS = `precision mediump float; varying vec3 vn; varying vec2 vu; uniform sampler2D t; uniform vec3 c; uniform float k; void main(){ vec3 n=normalize(vn); float l=.42+.5*max(0.,dot(n,normalize(vec3(.4,.8,.6))))+.16*max(0.,dot(n,normalize(vec3(-.7,.1,.4)))); vec3 a=mix(pow(c,vec3(.4545)),texture2D(t,vu).rgb*mix(vec3(1.),pow(c,vec3(.4545))*1.25,step(1.5,k)),min(k,1.)); gl_FragColor=vec4(a*l,1.); }`;
// Materials whose own picture is laid out for them; the others are walls and metals, coloured by the model.
const Sheets = new Set(["Sign", "Shop", "Window", "Interior"]);

let gl, prog, loc, canvas;
function start() {
  canvas = document.createElement("canvas"); canvas.width = canvas.height = 480;
  gl = canvas.getContext("webgl", { antialias: true, preserveDrawingBuffer: true, alpha: true });
  if (!gl) throw new Error("WebGL");
  const s = (t, x) => { const o = gl.createShader(t); gl.shaderSource(o, x); gl.compileShader(o); return o; };
  prog = gl.createProgram(); gl.attachShader(prog, s(gl.VERTEX_SHADER, VS)); gl.attachShader(prog, s(gl.FRAGMENT_SHADER, FS)); gl.linkProgram(prog); gl.useProgram(prog);
  loc = { p: gl.getAttribLocation(prog, "p"), n: gl.getAttribLocation(prog, "n"), u: gl.getAttribLocation(prog, "u"), m: gl.getUniformLocation(prog, "m"), c: gl.getUniformLocation(prog, "c"), k: gl.getUniformLocation(prog, "k") };
  gl.enable(gl.DEPTH_TEST);
}

const pictures = new Map();
function picture(file) {
  if (!pictures.has(file)) pictures.set(file, (async () => {
    // Small is enough here, and seventy large ones would fill the graphics card.
    const b = await createImageBitmap(await (await fetch("/files/" + file)).blob(), { resizeWidth: 1024, resizeHeight: 1024, resizeQuality: "medium" }), t = gl.createTexture();
    gl.bindTexture(gl.TEXTURE_2D, t); gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGB, gl.RGB, gl.UNSIGNED_BYTE, b); gl.generateMipmap(gl.TEXTURE_2D); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR_MIPMAP_LINEAR); b.close(); return t;
  })());
  return pictures.get(file);
}

const models = new Map();
/** Kept once read. Buffers that come and go lost whole parts on some drivers, and all models together are not much. */
const read = asset => { if (!models.has(asset.file)) models.set(asset.file, load(asset)); return models.get(asset.file); };
/** Reads a .glb: the parts of all its meshes, moved to where their nodes stand. */
async function load(asset) {
  const data = await (await fetch("/files/" + asset.file)).arrayBuffer(), v = new DataView(data), n = v.getUint32(12, true), j = JSON.parse(new TextDecoder().decode(new Uint8Array(data, 20, n))), bin = 20 + n + 8;
  const Types = { 5121: Uint8Array, 5123: Uint16Array, 5125: Uint32Array, 5126: Float32Array }, Wide = { SCALAR: 1, VEC2: 2, VEC3: 3, VEC4: 4 };
  const get = i => { const a = j.accessors[i], b = j.bufferViews[a.bufferView], T = Types[a.componentType], w = Wide[a.type], from = bin + (b.byteOffset ?? 0) + (a.byteOffset ?? 0), step = b.byteStride ?? w * T.BYTES_PER_ELEMENT, out = new T(a.count * w);
    for (let k = 0; k < a.count; k++) out.set(new T(data.slice(from + k * step, from + k * step + w * T.BYTES_PER_ELEMENT)), k * w); return out; };
  const parts = [], lo = [1e9, 1e9, 1e9], hi = [-1e9, -1e9, -1e9];
  for (const node of j.nodes ?? []) {
    if (node.mesh == null) continue;
    const [tx, ty, tz] = node.translation ?? [0, 0, 0];
    for (const q of j.meshes[node.mesh].primitives) {
      const P = get(q.attributes.POSITION), N = q.attributes.NORMAL != null ? get(q.attributes.NORMAL) : new Float32Array(P.length).fill(.577), U = q.attributes.TEXCOORD_0 != null ? get(q.attributes.TEXCOORD_0) : new Float32Array(P.length / 3 * 2);
      for (let i = 0; i < P.length; i += 3) { P[i] += tx; P[i + 1] += ty; P[i + 2] += tz; for (let a = 0; a < 3; a++) { lo[a] = Math.min(lo[a], P[i + a]); hi[a] = Math.max(hi[a], P[i + a]); } }
      const I = q.indices != null ? Uint32Array.from(get(q.indices)) : Uint32Array.from({ length: P.length / 3 }, (_, i) => i), mat = j.materials?.[q.material] ?? {}, use = asset.materials[mat.name], buf = (d, w) => {
          const e = new Float32Array(I.length * w); for (let i = 0; i < I.length; i++) for (let k = 0; k < w; k++) e[i * w + k] = d[I[i] * w + k];
          const b = gl.createBuffer(); gl.bindBuffer(gl.ARRAY_BUFFER, b); gl.bufferData(gl.ARRAY_BUFFER, e, gl.STATIC_DRAW); return b;
        };
      parts.push({ p: buf(P, 3), n: buf(N, 3), u: buf(U, 2), count: I.length, colour: (mat.pbrMetallicRoughness?.baseColorFactor ?? [.6, .6, .6, 1]).slice(0, 3), use, tex: use?.file ? await picture("textures/" + use.file) : null });
    }
  }
  return { parts, mid: lo.map((l, i) => (l + hi[i]) / 2), r: Math.max(.05, Math.hypot(...hi.map((q, i) => q - lo[i])) / 2) };
}

function matrix(m, yaw, pitch, zoom) {
  const d = m.r * 3.1 / zoom, f = 1 / Math.tan(.36), near = Math.max(d - m.r * 1.3, m.r * .02), far = d + m.r * 1.6, cy = Math.cos(yaw), sy = Math.sin(yaw), cp = Math.cos(pitch), sp = Math.sin(pitch);
  // Turn about the middle, step back, project.
  const r = [[cy, 0, -sy], [-sp * sy, cp, -sp * cy], [cp * sy, sp, cp * cy]], t = r.map(a => -(a[0] * m.mid[0] + a[1] * m.mid[1] + a[2] * m.mid[2])); t[2] -= d;
  const A = (far + near) / (near - far), B = 2 * far * near / (near - far), out = new Float32Array(16);
  for (let c = 0; c < 4; c++) { const x = c < 3 ? r[0][c] : t[0], y = c < 3 ? r[1][c] : t[1], z = c < 3 ? r[2][c] : t[2]; out[c * 4] = x * f; out[c * 4 + 1] = y * f; out[c * 4 + 2] = z * A + (c === 3 ? B : 0); out[c * 4 + 3] = -z; }
  return out;
}

function paint(m, yaw, pitch, zoom) {
  gl.viewport(0, 0, 480, 480); gl.clearColor(0, 0, 0, 0); gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT); gl.uniformMatrix4fv(loc.m, false, matrix(m, yaw, pitch, zoom));
  for (const q of m.parts) {
    for (const [a, w, b] of [[loc.p, 3, q.p], [loc.n, 3, q.n], [loc.u, 2, q.u]]) { gl.bindBuffer(gl.ARRAY_BUFFER, b); gl.enableVertexAttribArray(a); gl.vertexAttribPointer(a, w, gl.FLOAT, false, 0, 0); }
    gl.uniform3fv(loc.c, q.colour); gl.uniform1f(loc.k, !q.tex ? 0 : Sheets.has(q.use.tech) ? 1 : 2); if (q.tex) gl.bindTexture(gl.TEXTURE_2D, q.tex);
    gl.drawArrays(gl.TRIANGLES, 0, q.count);
  }
  gl.finish();
}

// One after the other: they share the picture they are drawn in.
let turn = Promise.resolve();
const queue = f => turn = turn.then(f, f);
const small = new Map();
/** A small picture of a model as an address for an img. */
export function thumbnail(asset) {
  if (!small.has(asset.id)) small.set(asset.id, queue(async () => { if (!gl) start(); const m = await read(asset); paint(m, .6, .35, 1);
    const c = document.createElement("canvas"); c.width = c.height = 220; c.getContext("2d").drawImage(canvas, 0, 0, 220, 220); return c.toDataURL("image/webp", .8); }));
  return small.get(asset.id);
}
/** A canvas in which the model can be turned with the mouse. */
export function viewer(asset) {
  const c = document.createElement("canvas"); c.className = "view"; c.width = c.height = 480;
  let model, yaw = .6, pitch = .35, zoom = 1, from = null, asked = false;
  const draw = () => { if (asked) return; asked = true; queue(() => { asked = false; if (!model) return; paint(model, yaw, pitch, zoom); const g = c.getContext("2d"); g.clearRect(0, 0, 480, 480); g.drawImage(canvas, 0, 0); }); };
  queue(async () => { if (!gl) start(); model = await read(asset); }).then(draw, () => { });
  c.onpointerdown = e => { from = [e.clientX, e.clientY]; c.setPointerCapture(e.pointerId); };
  c.onpointermove = e => { if (!from) return; yaw += (e.clientX - from[0]) * .01; pitch = Math.max(-1.5, Math.min(1.5, pitch + (e.clientY - from[1]) * .01)); from = [e.clientX, e.clientY]; draw(); };
  c.onpointerup = () => from = null;
  c.onwheel = e => { e.preventDefault(); zoom = Math.max(.4, Math.min(8, zoom * Math.exp(-e.deltaY * .001))); draw(); };
  return { canvas: c, close: () => { model = null; } };
}
