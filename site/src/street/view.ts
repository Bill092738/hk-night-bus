// Draws a street from street/Street.cs with plain WebGL 2: wet ground that
// mirrors the street, neon, haze, rain and a bus that calls at every stop.
import {
  blurFragment, faceFragment, faceVertex, finalFragment, rainFragment, rainVertex, screenVertex, spotFragment, spotVertex,
} from "./shaders.ts";

export interface StreetData {
  faces: Float32Array<ArrayBuffer>;
  lights: Float32Array<ArrayBuffer>;
  way: Float32Array<ArrayBuffer>;
  stops: number[];
  /** From where to where the way is under a hill, if it is anywhere. */
  tunnel?: [number, number];
}
export type Mode = "ride" | "plan";
export interface SignLights {
  vertical: number[][];
  horizontal: number[][];
}

type V3 = [number, number, number];
type Shader = { program: WebGLProgram; at: (name: string) => WebGLUniformLocation | null };
type Picture = { texture: WebGLTexture; frame: WebGLFramebuffer; w: number; h: number };

const add = (a: V3, b: V3, k = 1): V3 => [a[0] + b[0] * k, a[1] + b[1] * k, a[2] + b[2] * k];
const cross = (a: V3, b: V3): V3 => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const unit = (a: V3): V3 => {
  const l = Math.hypot(...a) || 1;
  return [a[0] / l, a[1] / l, a[2] / l];
};
const mix = (a: number, b: number, k: number) => a + (b - a) * k;

const rain = 1400;
const floats = 16;

export class StreetView {
  mode: Mode = "ride";
  paused = false;
  /** Where the bus is, metres along the route. */
  s = 46;
  /** Called with the place of every stop on the screen while the whole route is shown. */
  onStops?: (places: { x: number; y: number }[]) => void;

  private readonly gl: WebGL2RenderingContext;
  private readonly canvas: HTMLCanvasElement;
  private readonly signs: SignLights;
  private readonly float: boolean;
  private readonly shaders: Record<"face" | "spot" | "rain" | "blur" | "final", Shader>;
  private readonly quad: WebGLBuffer;
  private readonly blades: WebGLTexture;
  private readonly wides: WebGLTexture;
  private readonly still = this.array();
  private readonly moving = this.array();
  private readonly spots = this.array();
  private readonly drops = this.array();
  private data?: StreetData;
  private faces = 0;
  private lamps = 0;
  private map?: Picture;
  private area: [number, number, number, number] = [0, 0, 1, 1];
  private extent: { mid: V3; w: number; h: number; heading: number } = { mid: [0, 0, 0], w: 1, h: 1, heading: 0 };
  private scene?: { multi: WebGLFramebuffer; buffers: WebGLRenderbuffer[]; flat: Picture; near: Picture[]; far: Picture[] };
  private time = 0;
  private waited = 0;
  private speed = 0;
  private shown = 0;
  private turn = 0;
  private lift = 0;
  private blend = 0;
  private last = 0;
  private frame = 0;
  private visible = false;
  private readonly end = new AbortController();

  constructor(canvas: HTMLCanvasElement, signs: SignLights, sheets: { blades: string; wides: string }) {
    const gl = canvas.getContext("webgl2", { antialias: false, alpha: false, powerPreference: "high-performance" });
    if (!gl) {
      throw new Error("no WebGL 2");
    }
    this.gl = gl;
    this.canvas = canvas;
    this.signs = signs;
    this.float = !!gl.getExtension("EXT_color_buffer_float") && !!gl.getExtension("OES_texture_float_linear");
    this.quad = gl.createBuffer()!;
    gl.bindBuffer(gl.ARRAY_BUFFER, this.quad);
    gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([0, 0, 1, 0, 0, 1, 1, 1]), gl.STATIC_DRAW);
    this.shaders = {
      face: this.shader(faceVertex, faceFragment),
      spot: this.shader(spotVertex, spotFragment),
      rain: this.shader(rainVertex, rainFragment),
      blur: this.shader(screenVertex, blurFragment),
      final: this.shader(screenVertex, finalFragment),
    };
    this.blades = this.sheet(sheets.blades);
    this.wides = this.sheet(sheets.wides);
    this.layout(this.still, [3, 3, 3, 3, 4]);
    this.layout(this.moving, [3, 3, 3, 3, 4]);
    this.layout(this.spots, [4, 3]);
    this.layout(this.drops, [4]);
    gl.bindBuffer(gl.ARRAY_BUFFER, this.drops.buffer);
    gl.bufferData(gl.ARRAY_BUFFER, Float32Array.from({ length: rain * 4 }, () => Math.random()), gl.STATIC_DRAW);
    this.look();
    const seen = new IntersectionObserver(([entry]) => {
      this.visible = entry.isIntersecting;
      this.wake();
    });
    const sized = new ResizeObserver(() => this.wake());
    seen.observe(canvas);
    sized.observe(canvas);
    const signal = this.end.signal;
    document.addEventListener("visibilitychange", () => this.wake(), { signal });
    signal.addEventListener("abort", () => {
      seen.disconnect();
      sized.disconnect();
      cancelAnimationFrame(this.frame);
    });
  }

  /** Stops drawing and listening. */
  close(): void {
    this.end.abort();
  }

  show(data: StreetData): void {
    const gl = this.gl;
    this.data = data;
    // Not at the terminus but where the neon is; it comes round to the terminus after the last stop.
    this.s = Math.max(112, data.stops[1] - 45);
    this.speed = 7;
    this.waited = 0;
    this.shown = 0;
    gl.bindBuffer(gl.ARRAY_BUFFER, this.still.buffer);
    gl.bufferData(gl.ARRAY_BUFFER, data.faces, gl.STATIC_DRAW);
    this.faces = data.faces.length / floats;
    this.shine(data);
    this.wake();
  }

  /** Draws again even while paused. */
  wake(): void {
    if (!this.frame) {
      this.frame = requestAnimationFrame((t) => this.tick(t));
    }
  }

  // --- set-up ---------------------------------------------------------------

  private array() {
    return { vao: undefined as WebGLVertexArrayObject | undefined, buffer: undefined as unknown as WebGLBuffer };
  }

  private layout(a: ReturnType<StreetView["array"]>, parts: number[]): void {
    const gl = this.gl;
    a.vao = gl.createVertexArray()!;
    a.buffer = gl.createBuffer()!;
    gl.bindVertexArray(a.vao);
    gl.bindBuffer(gl.ARRAY_BUFFER, this.quad);
    gl.enableVertexAttribArray(0);
    gl.vertexAttribPointer(0, 2, gl.FLOAT, false, 0, 0);
    gl.bindBuffer(gl.ARRAY_BUFFER, a.buffer);
    const stride = parts.reduce((x, y) => x + y, 0) * 4;
    let from = 0;
    parts.forEach((n, i) => {
      gl.enableVertexAttribArray(i + 1);
      gl.vertexAttribPointer(i + 1, n, gl.FLOAT, false, stride, from);
      gl.vertexAttribDivisor(i + 1, 1);
      from += n * 4;
    });
    gl.bindVertexArray(null);
  }

  private shader(vertex: string, fragment: string): Shader {
    const gl = this.gl;
    const program = gl.createProgram()!;
    for (const [type, source] of [[gl.VERTEX_SHADER, vertex], [gl.FRAGMENT_SHADER, fragment]] as const) {
      const s = gl.createShader(type)!;
      gl.shaderSource(s, source);
      gl.compileShader(s);
      if (!gl.getShaderParameter(s, gl.COMPILE_STATUS)) {
        throw new Error(gl.getShaderInfoLog(s) ?? "shader");
      }
      gl.attachShader(program, s);
    }
    gl.linkProgram(program);
    if (!gl.getProgramParameter(program, gl.LINK_STATUS)) {
      throw new Error(gl.getProgramInfoLog(program) ?? "program");
    }
    const places = new Map<string, WebGLUniformLocation | null>();
    return {
      program,
      at: (name) => {
        if (!places.has(name)) {
          places.set(name, gl.getUniformLocation(program, name));
        }
        return places.get(name)!;
      },
    };
  }

  private sheet(url: string): WebGLTexture {
    const gl = this.gl;
    const t = gl.createTexture()!;
    gl.bindTexture(gl.TEXTURE_2D, t);
    gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, 1, 1, 0, gl.RGBA, gl.UNSIGNED_BYTE, new Uint8Array([0, 0, 0, 255]));
    const image = new Image();
    image.onload = () => {
      gl.bindTexture(gl.TEXTURE_2D, t);
      gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, gl.RGBA, gl.UNSIGNED_BYTE, image);
      gl.generateMipmap(gl.TEXTURE_2D);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR_MIPMAP_LINEAR);
      this.wake();
    };
    image.src = url;
    return t;
  }

  private picture(w: number, h: number, float: boolean): Picture {
    const gl = this.gl;
    const texture = gl.createTexture()!;
    const frame = gl.createFramebuffer()!;
    gl.bindTexture(gl.TEXTURE_2D, texture);
    gl.texStorage2D(gl.TEXTURE_2D, 1, float ? gl.RGBA16F : gl.RGBA8, w, h);
    for (const [name, value] of [
      [gl.TEXTURE_MIN_FILTER, gl.LINEAR], [gl.TEXTURE_MAG_FILTER, gl.LINEAR],
      [gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE], [gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE],
    ]) {
      gl.texParameteri(gl.TEXTURE_2D, name, value);
    }
    gl.bindFramebuffer(gl.FRAMEBUFFER, frame);
    gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.TEXTURE_2D, texture, 0);
    return { texture, frame, w, h };
  }

  private drop(p: Picture): void {
    this.gl.deleteTexture(p.texture);
    this.gl.deleteFramebuffer(p.frame);
  }

  private resize(): void {
    const gl = this.gl;
    const k = Math.min(devicePixelRatio || 1, 1.5);
    const w = Math.max(2, Math.round(this.canvas.clientWidth * k));
    const h = Math.max(2, Math.round(this.canvas.clientHeight * k));
    if (this.scene && this.canvas.width === w && this.canvas.height === h) {
      return;
    }
    if (this.scene) {
      for (const p of [this.scene.flat, ...this.scene.near, ...this.scene.far]) {
        this.drop(p);
      }
      this.scene.buffers.forEach((b) => gl.deleteRenderbuffer(b));
      gl.deleteFramebuffer(this.scene.multi);
    }
    this.canvas.width = w;
    this.canvas.height = h;
    const multi = gl.createFramebuffer()!;
    gl.bindFramebuffer(gl.FRAMEBUFFER, multi);
    const samples = Math.min(4, gl.getParameter(gl.MAX_SAMPLES) as number);
    const buffers = [
      [gl.COLOR_ATTACHMENT0, this.float ? gl.RGBA16F : gl.RGBA8],
      [gl.DEPTH_ATTACHMENT, gl.DEPTH_COMPONENT24],
    ].map(([slot, format]) => {
      const b = gl.createRenderbuffer()!;
      gl.bindRenderbuffer(gl.RENDERBUFFER, b);
      gl.renderbufferStorageMultisample(gl.RENDERBUFFER, samples, format, w, h);
      gl.framebufferRenderbuffer(gl.FRAMEBUFFER, slot, gl.RENDERBUFFER, b);
      return b;
    });
    const pair = (n: number) => [0, 1].map(() => this.picture(Math.max(2, w >> n), Math.max(2, h >> n), this.float));
    this.scene = { multi, buffers, flat: this.picture(w, h, this.float), near: pair(2), far: pair(4) };
  }

  /** Drag to look round. */
  private look(): void {
    let from: { x: number; y: number } | undefined;
    const until = { signal: this.end.signal };
    this.canvas.addEventListener("pointerdown", (e) => {
      from = { x: e.clientX, y: e.clientY };
      this.canvas.setPointerCapture(e.pointerId);
    }, until);
    this.canvas.addEventListener("pointermove", (e) => {
      if (!from) {
        return;
      }
      this.turn += (e.clientX - from.x) * 0.005;
      this.lift = Math.min(0.9, Math.max(-0.35, this.lift + (e.clientY - from.y) * 0.004));
      from = { x: e.clientX, y: e.clientY };
      this.wake();
    }, until);
    for (const end of ["pointerup", "pointercancel"]) {
      this.canvas.addEventListener(end, () => (from = undefined), until);
    }
    this.canvas.addEventListener("dblclick", () => {
      this.turn = this.lift = 0;
      this.wake();
    }, until);
  }

  // --- light ----------------------------------------------------------------

  /** All lamps and signs, painted from above into one picture that the shader looks light up in. */
  private shine({ lights, way }: StreetData): void {
    const gl = this.gl;
    let [x0, z0, x1, z1] = [1e9, 1e9, -1e9, -1e9];
    for (let i = 0; i < way.length; i += 4) {
      x0 = Math.min(x0, way[i]); x1 = Math.max(x1, way[i]);
      z0 = Math.min(z0, way[i + 1]); z1 = Math.max(z1, way[i + 1]);
    }
    // The route measured along the line from its start to its end, and across.
    const end = way.length - 4;
    const f = unit([way[end] - way[0], 0, way[end + 1] - way[1]]);
    let [a0, a1, b0, b1] = [1e9, -1e9, 1e9, -1e9];
    for (let i = 0; i < way.length; i += 4) {
      const a = way[i] * f[0] + way[i + 1] * f[2];
      const b = way[i] * -f[2] + way[i + 1] * f[0];
      a0 = Math.min(a0, a); a1 = Math.max(a1, a);
      b0 = Math.min(b0, b); b1 = Math.max(b1, b);
    }
    const [a, b] = [(a0 + a1) / 2, (b0 + b1) / 2];
    this.extent = { mid: [f[0] * a - f[2] * b, 0, f[2] * a + f[0] * b], w: a1 - a0, h: b1 - b0, heading: Math.atan2(f[0], f[2]) };
    x0 -= 95; z0 -= 95; x1 += 95; z1 += 95;
    this.area = [x0, z0, 1 / (x1 - x0), 1 / (z1 - z0)];
    const n = lights.length / 6;
    const spots = new Float32Array(n * 7);
    for (let i = 0; i < n; i++) {
      const [x, y, z, kind, size, cell] = lights.subarray(i * 6, i * 6 + 6);
      let rgb: number[] = [1, 0.5, 0.14];
      let radius = 15;
      let power = 0.17;
      if (kind === 1 || kind === 2) {
        rgb = this.signs[kind === 1 ? "vertical" : "horizontal"][cell];
        power = Math.min(1.2, 0.12 + size * 0.06) * 0.85;
        radius = 7 + Math.sqrt(size) * 1.6;
      } else if (kind === 3) {
        rgb = cell ? [0.95, 0.92, 0.74] : [1, 0.74, 0.44];
        power = 0.09 * size;
        radius = 5;
      } else if (kind === 4) {
        rgb = [1, 0.86, 0.66];
        power = 0.07;
        radius = 5;
      } else if (kind === 5) {
        // Tubes in a tunnel.
        rgb = [0.92, 1, 0.86];
        power = 0.16;
        radius = 9;
      }
      spots.set([x, y, z, radius, rgb[0] * power, rgb[1] * power, rgb[2] * power], i * 7);
    }
    this.lamps = n;
    gl.bindBuffer(gl.ARRAY_BUFFER, this.spots.buffer);
    gl.bufferData(gl.ARRAY_BUFFER, spots, gl.STATIC_DRAW);
    if (this.map) {
      this.drop(this.map);
    }
    const size = (l: number) => Math.min(2048, Math.ceil(l * 1.6));
    this.map = this.picture(size(x1 - x0), size(z1 - z0), this.float);
    gl.viewport(0, 0, this.map.w, this.map.h);
    gl.clearColor(0, 0, 0, 0);
    gl.clear(gl.COLOR_BUFFER_BIT);
    const s = this.shaders.spot;
    gl.useProgram(s.program);
    gl.uniform1f(s.at("onMap"), 1);
    gl.uniform4f(s.at("area"), ...this.area);
    gl.disable(gl.DEPTH_TEST);
    gl.enable(gl.BLEND);
    gl.blendFunc(gl.ONE, gl.ONE);
    gl.bindVertexArray(this.spots.vao!);
    gl.drawArraysInstanced(gl.TRIANGLE_STRIP, 0, 4, n);
  }

  // --- the bus ----------------------------------------------------------------

  private at(s: number): { p: V3; f: V3; r: V3 } {
    const way = this.data!.way;
    const last = way.length / 4 - 1;
    const c = Math.min(last - 0.001, Math.max(0, s));
    const i = Math.floor(c);
    const k = c - i;
    const g = (j: number) => mix(way[i * 4 + j], way[i * 4 + 4 + j], k);
    const f = unit([g(2), 0, g(3)]);
    return { p: [g(0), 0, g(1)], f, r: [-f[2], 0, f[0]] };
  }

  private drive(dt: number): void {
    const stops = this.data!.stops;
    if (this.waited > 0) {
      this.waited -= dt;
      this.speed = 0;
      if (this.waited <= 0 && this.s >= stops[stops.length - 1] - 1) {
        this.s = 46;
        this.shown = 0;
        this.waited = 2;
      }
      return;
    }
    const next = stops.find((x) => x > this.s + 0.3) ?? stops[stops.length - 1];
    const wanted = Math.min(10, Math.sqrt(Math.max(0, next - this.s) * 2 * 1.8) + 0.15);
    this.speed = Math.min(wanted, this.speed + dt * 2);
    this.s = Math.min(next, this.s + this.speed * dt);
    if (next - this.s < 0.05) {
      this.s = next;
      this.waited = 3;
    }
  }

  /** Boxes for the bus, with two rows of lit windows. */
  private bus(): Float32Array<ArrayBuffer> {
    const { p } = this.at(this.s);
    const a = this.at(this.s + 4).p;
    const b = this.at(this.s - 4).p;
    const f = unit(add(a, b, -1));
    const r: V3 = [-f[2], 0, f[0]];
    const out: number[] = [];
    const face = (x: number, y: number, z: number, u: V3, v: V3, rgb: V3, kind: number, i = 0, j = 0, k = 0) =>
      out.push(...add(add(add(p, r, x), f, z), [0, y, 0]), ...u, ...v, ...rgb, kind, i, j, k);
    const along = (l: number): V3 => [f[0] * l, 0, f[2] * l];
    const across = (l: number): V3 => [r[0] * l, 0, r[2] * l];
    const up = (l: number): V3 => [0, l, 0];
    const red: V3 = [0.62, 0.05, 0.035];
    for (const x of [-1.25, 1.25]) {
      face(x, 0.35, -6, along(12), up(4.05), red, 0);
      const o = x * 1.012;
      face(o, 2.28, -5.95, along(11.9), up(0.2), [0.7, 0.6, 0.4], 0);
      for (const [y, h] of [[1.2, 0.95], [3.0, 0.95]]) {
        for (let i = 0; i < 8; i++) {
          face(o, y, -5.75 + i * 1.44, along(1.34), up(h), [1, 0.86, 0.62], 9, 0.5);
        }
      }
    }
    face(-1.25, 0.35, 6, across(2.5), up(4.05), red, 0);
    face(-1.25, 0.35, -6, across(2.5), up(4.05), red, 0);
    face(-1.25, 4.4, -6, across(2.5), along(12), [0.5, 0.46, 0.4], 0);
    face(-1.15, 3.0, -6.02, across(2.3), up(0.95), [1, 0.86, 0.62], 9, 0.45);
    face(-0.5, 2.35, -6.02, across(1), up(0.32), [1, 0.62, 0.12], 9, 1.6);
    face(-1.15, 1.3, 6.02, across(2.3), up(1.1), [0.05, 0.05, 0.06], 9, 1);
    face(-1.15, 3.0, 6.02, across(2.3), up(0.95), [1, 0.86, 0.62], 9, 0.4);
    face(-0.9, 2.5, 6.02, across(1.8), up(0.36), [1, 0.62, 0.12], 9, 1.8);
    for (const x of [-1.1, 0.75]) {
      face(x, 0.75, 6.03, across(0.35), up(0.2), [1, 0.93, 0.78], 9, 9);
      face(x, 0.9, -6.03, across(0.35), up(0.35), [1, 0.05, 0.02], 9, this.speed < 1 || this.waited > 0 ? 6 : 2.2);
    }
    return new Float32Array(out);
  }

  // --- a frame ----------------------------------------------------------------

  private tick(now: number): void {
    this.frame = 0;
    if (!this.visible || document.hidden || !this.data || this.end.signal.aborted || this.gl.isContextLost()) {
      this.last = 0;
      return;
    }
    const dt = this.last ? Math.min(0.1, (now - this.last) / 1000) : 0.016;
    this.last = now;
    const plan = this.mode === "plan" ? 1 : 0;
    const moving = this.shown < 1 || Math.abs(this.blend - plan) > 0.001;
    this.shown = Math.min(1, this.shown + dt * 1.4);
    this.blend = Math.abs(this.blend - plan) < 0.002 ? plan : this.blend + (plan - this.blend) * (1 - Math.exp(-dt * 3));
    if (!this.paused) {
      this.time += dt;
      this.drive(dt);
    }
    this.draw();
    if (!this.paused || moving) {
      this.wake();
    } else {
      this.last = 0;
    }
  }

  private camera() {
    const aspect = this.canvas.clientWidth / Math.max(1, this.canvas.clientHeight);
    // Behind the bus and over its roof, or high above the whole route.
    const back = this.at(this.s - 20);
    const far = this.at(this.s + 30);
    const target: V3 = add(far.p, [0, 4.4, 0]);
    let eye: V3 = add(add(back.p, [0, 5.7, 0]), back.r, 1.1);
    let dir = add(target, eye, -1);
    const yaw = Math.atan2(dir[0], dir[2]) - this.turn;
    const pitch = Math.asin(unit(dir)[1]) - this.lift;
    dir = [Math.sin(yaw) * Math.cos(pitch), Math.sin(pitch), Math.cos(yaw) * Math.cos(pitch)];
    const b = this.blend;
    let k = 0;
    if (b > 0) {
      k = b * b * (3 - 2 * b);
      // Seen from the side, so that the route runs across the picture from left to right.
      const { mid, w, h, heading } = this.extent;
      const spin = heading - Math.PI / 2 - this.turn;
      const tilt = 1.02 + this.lift * 0.6;
      const away = Math.max((w + 110) / aspect, (h + 90) * Math.sin(tilt)) / 2 / Math.tan(0.27);
      const from: V3 = [Math.sin(spin) * Math.cos(tilt), Math.sin(tilt), Math.cos(spin) * Math.cos(tilt)];
      const high = add(mid, from, away);
      const down = unit(add(mid, high, -1));
      eye = [mix(eye[0], high[0], k), mix(eye[1], high[1], k), mix(eye[2], high[2], k)];
      dir = unit([mix(dir[0], down[0], k), mix(dir[1], down[1], k), mix(dir[2], down[2], k)]);
    }
    const right = unit(cross(dir, [0, 1, 0]));
    const up = cross(right, dir);
    const fov = mix(aspect < 1 ? 1.25 : 0.98, 0.54, k);
    const near = mix(0.5, 60, k);
    const farthest = mix(700, 6000, k);
    const t = 1 / Math.tan(fov / 2);
    const zz = (farthest + near) / (near - farthest);
    const zw = (2 * farthest * near) / (near - farthest);
    // The eye is taken off in the shader, as in the game.
    const matrix = new Float32Array([
      (right[0] * t) / aspect, up[0] * t, -dir[0] * zz, dir[0],
      (right[1] * t) / aspect, up[1] * t, -dir[1] * zz, dir[1],
      (right[2] * t) / aspect, up[2] * t, -dir[2] * zz, dir[2],
      0, 0, zw, 0,
    ]);
    return { eye, right, up, matrix, k };
  }

  private draw(): void {
    this.resize();
    const gl = this.gl;
    const { multi, flat, near, far } = this.scene!;
    const { eye, right, up, matrix, k } = this.camera();
    const [w, h] = [this.canvas.width, this.canvas.height];
    const bus = this.bus();
    gl.bindBuffer(gl.ARRAY_BUFFER, this.moving.buffer);
    gl.bufferData(gl.ARRAY_BUFFER, bus, gl.STREAM_DRAW);

    gl.bindFramebuffer(gl.FRAMEBUFFER, multi);
    gl.viewport(0, 0, w, h);
    gl.clearColor(0.06, 0.034, 0.02, 1);
    if (k > 0) {
      gl.clearColor(mix(0.06, 0.008, k), mix(0.034, 0.008, k), mix(0.02, 0.01, k), 1);
    }
    gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);
    gl.enable(gl.DEPTH_TEST);
    gl.depthFunc(gl.LEQUAL);
    const s = this.shaders.face;
    gl.useProgram(s.program);
    gl.uniformMatrix4fv(s.at("viewProj"), false, matrix);
    gl.uniform3f(s.at("eye"), ...eye);
    gl.uniform1f(s.at("time"), this.time);
    gl.uniform1f(s.at("fog"), mix(0.0125, 0.00012, Math.sqrt(k)));
    gl.uniform1f(s.at("plan"), k > 0.5 ? 1 : 0);
    gl.uniform4f(s.at("glowArea"), ...this.area);
    [this.blades, this.wides, this.map!.texture].forEach((t, i) => {
      gl.activeTexture(gl.TEXTURE0 + i);
      gl.bindTexture(gl.TEXTURE_2D, t);
      gl.uniform1i(s.at(["blades", "wides", "glow"][i]), i);
    });
    const both = () => {
      gl.bindVertexArray(this.still.vao!);
      gl.drawArraysInstanced(gl.TRIANGLE_STRIP, 0, 4, this.faces);
      gl.bindVertexArray(this.moving.vao!);
      gl.drawArraysInstanced(gl.TRIANGLE_STRIP, 0, 4, bus.length / floats);
    };
    // First the street upside down, then the ground over it, which lets it through where it is wet.
    if (k < 0.5) {
      gl.disable(gl.BLEND);
      gl.uniform1f(s.at("mirror"), -1);
      both();
      gl.clear(gl.DEPTH_BUFFER_BIT);
    }
    gl.enable(gl.BLEND);
    gl.blendFunc(gl.SRC_ALPHA, gl.ONE_MINUS_SRC_ALPHA);
    gl.uniform1f(s.at("mirror"), 1);
    both();

    // Halos in the wet air.
    gl.depthMask(false);
    gl.blendFunc(gl.ONE, gl.ONE);
    const g = this.shaders.spot;
    gl.useProgram(g.program);
    gl.uniform1f(g.at("onMap"), 0);
    gl.uniformMatrix4fv(g.at("viewProj"), false, matrix);
    gl.uniform3f(g.at("eye"), ...eye);
    const halo = mix(0.33, 0.6, k);
    gl.uniform3f(g.at("right"), right[0] * halo, right[1] * halo, right[2] * halo);
    gl.uniform3f(g.at("up"), up[0] * halo, up[1] * halo, up[2] * halo);
    gl.blendColor(0, 0, 0, mix(0.07, 0.3, k));
    gl.blendFunc(gl.CONSTANT_ALPHA, gl.ONE);
    gl.bindVertexArray(this.spots.vao!);
    gl.drawArraysInstanced(gl.TRIANGLE_STRIP, 0, 4, this.lamps);
    const [into, out] = this.data!.tunnel ?? [0, 0];
    if (k < 0.3 && !(this.s > into && this.s < out)) {
      const r = this.shaders.rain;
      gl.blendFunc(gl.ONE, gl.ONE);
      gl.useProgram(r.program);
      gl.uniformMatrix4fv(r.at("viewProj"), false, matrix);
      gl.uniform3f(r.at("eye"), ...eye);
      gl.uniform3f(r.at("right"), ...right);
      gl.uniform1f(r.at("time"), this.time);
      gl.bindVertexArray(this.drops.vao!);
      gl.drawArraysInstanced(gl.TRIANGLE_STRIP, 0, 4, rain);
    }
    gl.depthMask(true);
    gl.disable(gl.BLEND);
    gl.disable(gl.DEPTH_TEST);

    gl.bindFramebuffer(gl.READ_FRAMEBUFFER, multi);
    gl.bindFramebuffer(gl.DRAW_FRAMEBUFFER, flat.frame);
    gl.blitFramebuffer(0, 0, w, h, 0, 0, w, h, gl.COLOR_BUFFER_BIT, gl.NEAREST);
    gl.activeTexture(gl.TEXTURE0);
    this.blur(flat, near[0], [1 / near[0].w, 0], 0.55);
    this.blur(near[0], near[1], [0, 1 / near[0].h], 0);
    this.blur(near[1], far[0], [1 / far[0].w, 0], 0);
    this.blur(far[0], far[1], [0, 1 / far[0].h], 0);
    const f = this.shaders.final;
    gl.bindFramebuffer(gl.FRAMEBUFFER, null);
    gl.viewport(0, 0, w, h);
    gl.useProgram(f.program);
    [flat, near[1], far[1]].forEach((p, i) => {
      gl.activeTexture(gl.TEXTURE0 + i);
      gl.bindTexture(gl.TEXTURE_2D, p.texture);
      gl.uniform1i(f.at(["picture", "bloom", "wideBloom"][i]), i);
    });
    gl.uniform1f(f.at("time"), this.time);
    gl.uniform1f(f.at("shown"), this.shown);
    gl.bindVertexArray(this.drops.vao!);
    gl.drawArrays(gl.TRIANGLE_STRIP, 0, 4);

    if (this.onStops) {
      this.onStops(k < 0.97 ? [] : this.data!.stops.map((x) => {
        const p = add(add(this.at(x).p, [0, 3, 0]), eye, -1);
        const c = [0, 1, 3].map((i) => matrix[i] * p[0] + matrix[4 + i] * p[1] + matrix[8 + i] * p[2] + matrix[12 + i]);
        return { x: (c[0] / c[2] + 1) / 2, y: (1 - c[1] / c[2]) / 2 };
      }));
    }
  }

  private blur(from: Picture, to: Picture, step: [number, number], cut: number): void {
    const gl = this.gl;
    const s = this.shaders.blur;
    gl.bindFramebuffer(gl.FRAMEBUFFER, to.frame);
    gl.viewport(0, 0, to.w, to.h);
    gl.useProgram(s.program);
    gl.bindTexture(gl.TEXTURE_2D, from.texture);
    gl.uniform1i(s.at("picture"), 0);
    gl.uniform2f(s.at("step_"), ...step);
    gl.uniform1f(s.at("cut"), cut);
    gl.bindVertexArray(this.drops.vao!);
    gl.drawArrays(gl.TRIANGLE_STRIP, 0, 4);
  }
}
