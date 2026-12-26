// GLSL for view.ts. The kinds of surface are numbered as in street/Street.cs.

const common = /* glsl */ `#version 300 es
precision highp float;
precision highp sampler2D;
float hash(vec2 p) { p = fract(p * vec2(.1031, .1030)); p += dot(p, p.yx + 33.33); return fract((p.x + p.y) * p.x * 7.13 + p.y); }
float noise(vec2 p) { vec2 i = floor(p), f = fract(p); f = f * f * (3. - 2. * f); return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y); }
`;

/** Every surface: one parallelogram, drawn once for each instance. */
export const faceVertex = common + /* glsl */ `
layout(location = 0) in vec2 corner;
layout(location = 1) in vec3 origin;
layout(location = 2) in vec3 edgeU;
layout(location = 3) in vec3 edgeV;
layout(location = 4) in vec3 rgb;
layout(location = 5) in vec4 info;
uniform mat4 viewProj;
uniform vec3 eye;
uniform float mirror, plan;    // mirror -1 draws what the wet ground reflects
out vec3 at; out vec2 uv; flat out vec3 normal; flat out vec3 tint; flat out vec4 what; flat out vec2 size;
void main() {
  at = origin + edgeU * corner.x + edgeV * corner.y;
  uv = corner; tint = rgb; what = info; size = vec2(length(edgeU), length(edgeV));
  normal = normalize(cross(edgeU, edgeV));
  if (mirror < 0. && (info.x > 4.5 && info.x < 6.5 || info.x > 11.5)) { gl_Position = vec4(2, 2, 2, 1); return; }      // the ground does not mirror itself
  vec3 p = at; p.y *= mirror;
  // Signs are taken down while the lens is right behind them, and the filling behind the street when the whole of it is shown.
  bool sign = info.x > 6.5 && info.x < 8.5 || info.x < .5 && info.y > .5;
  if (plan < .5 ? sign && distance(origin + (edgeU + edgeV) * .5, eye) < 10. : info.x > 9.5 && info.x < 10.5) { gl_Position = vec4(2, 2, 2, 1); return; }
  gl_Position = viewProj * vec4(p - eye, 1);
  if (plan < .5 && info.x > 4.5 && info.x < 5.5 && info.z < -.5) gl_Position = vec4(2, 2, 2, 1);      // drawn on the map only
  if (plan > .5 && info.x > 4.5 && info.x < 5.5 && info.w > .5) gl_Position.z = -.99 * gl_Position.w;    // the route on top of everything
}`;

export const faceFragment = common + /* glsl */ `
in vec3 at; in vec2 uv; flat in vec3 normal; flat in vec3 tint; flat in vec4 what; flat in vec2 size;
uniform vec3 eye;
uniform float time, mirror, fog, plan;
uniform sampler2D blades, wides, glow;
uniform vec4 glowArea;          // where the light map lies: corner and one over its size
out vec4 colour;

vec3 lights(vec3 p) { return texture(glow, (p.xz - glowArea.xy) * glowArea.zw).rgb; }
float box(vec2 p, vec2 lo, vec2 hi) { vec2 w = fwidth(p) * .7 + 1e-4, a = smoothstep(lo - w, lo + w, p) * smoothstep(hi + w, hi - w, p); return a.x * a.y; }

void main() {
  vec3 v = eye - at; float far = length(v); v /= far;
  vec3 n = dot(normal, v) < 0. ? -normal : normal;
  if (plan > .5) n = normal;
  float kind = what.x; vec2 m = uv * size;
  // Light falls off upwards: lamps and most signs hang below ten metres.
  vec3 l = lights(at + n * .9) * exp(-max(at.y - 5., 0.) / 9.) * (.55 + .45 * abs(n.y)) + vec3(.010, .011, .016);
  if (plan > .5) l = l * 2.6 + vec3(.05, .05, .06);
  vec3 c = tint * l; float a = 1.;
  float grime = .72 + .5 * noise(vec2(dot(at.xz, vec2(1.3, .9)), at.y * .35) * 2.1);

  if (kind < .5) c *= grime;
  else if (kind < 1.5) {                                  // one floor of a house
    vec2 q = vec2(uv.x * 3., uv.y * 3.2); float style = what.y, seed = what.w, pane = 0.; vec2 w = vec2(0);
    if (style < .5) { float s = step(1.5, q.x); w = vec2(q.x - .25 - s * 1.4, q.y - .95); pane = box(w, vec2(0), vec2(1.1, 1.5)); }
    else if (style < 1.5) { w = q - vec2(.3, .9); pane = box(w, vec2(0), vec2(2.4, 1.6)); }
    else if (style < 2.5) { w = q - vec2(.2, 1.05); pane = box(w, vec2(0), vec2(2.6, 1.75)); c *= q.y < 1.05 ? 1.25 : .5; }
    else if (style < 3.5) { w = q - vec2(0, 1.); pane = box(w, vec2(-1), vec2(4., 1.55)); }
    else if (style < 4.5) { w = q - vec2(1., 1.3); pane = box(w, vec2(0), vec2(.9, .9)); }
    else { w = q - vec2(1.1, 1.); pane = box(w, vec2(0), vec2(.8, 1.6)); }
    float bars = 1. - box(vec2(fract(w.x / .55) - .06, .5), vec2(0, 0), vec2(.90, 1)) * box(vec2(.5, fract((w.y + .02) / 1.05) - .05), vec2(0), vec2(1, .92));
    vec3 warm = seed < .55 ? vec3(1., .60, .27) : seed < .88 ? vec3(.72, .95, .86) : vec3(.35, .48, 1.);
    float curtain = .55 + .45 * step(.35 + .3 * seed, fract(w.x * .42 + seed * 7.)) + .12 * sin(w.x * 34.);
    vec3 glass = what.z > .5 ? warm * (.30 + .5 * seed) * curtain * (1.15 - .35 * uv.y) : l * .10 + vec3(.004, .006, .010);
    c = mix(c * grime * smoothstep(0., .04, uv.y), mix(glass, c * .35, bars * .85), pane);
  }
  else if (kind < 2.5) {                                  // a shop, open to the street
    vec2 q = vec2(m.x, m.y); float in_ = box(q, vec2(.16, .02), vec2(size.x - .16, 2.66));
    vec3 light = what.w < .45 ? vec3(1., .74, .46) : vec3(.96, .95, .80);
    vec2 cell = floor(q * vec2(5., 2.6)); float h = hash(cell + what.w * 91.);
    vec3 goods = mix(vec3(.55), vec3(hash(cell + 3.), hash(cell + 7.) * .8, hash(cell + 13.) * .7), .6) * step(fract(q.y * 2.6), .35 + .5 * h);
    vec3 room = light * (goods * .55 + .16 + .5 * smoothstep(1.9, 2.6, q.y)) * what.z * step(.05, abs(fract(q.x / 1.) - .5));
    c = mix(c * grime, room * 1.1, in_);
    c += light * box(q, vec2(.2, 2.60), vec2(size.x - .2, 2.70)) * 5. * what.z;
  }
  else if (kind < 3.5) c *= (.75 + .25 * step(.5, fract(m.y * 6.))) * grime;
  else if (kind < 4.5) { float in_ = box(m, vec2(1., 0), vec2(2., 2.4)); c = mix(c * grime, vec3(1., .72, .42) * .10 * what.z * step(.25, fract(m.x * 7.)), in_); c += vec3(1., .72, .42) * 3. * what.z * box(m, vec2(1.36, 2.52), vec2(1.64, 2.62)); }
  else if (kind < 7.5 && kind > 4.5 && kind < 6.5) {       // road and pavement: what is not mirrored
    float wetness = smoothstep(.42, .60, noise(at.xz * .33) * .65 + noise(at.xz * 1.7) * .35);
    float fres = .10 + .80 * pow(1. - max(v.y, 0.), 3.);
    c = tint * l * (kind < 5.5 ? 1.1 : 1.3) * (.8 + .4 * noise(at.xz * 5.));
    if (kind > 5.5) c *= .82 + .18 * step(.04, min(fract(at.x * 1.6), fract(at.z * 1.6)));
    if (what.z > .5) {
      float e = min(m.x, size.x - m.x);
      c = mix(c, vec3(.55, .36, .05) * (l + .02), max(box(vec2(e, .5), vec2(.36, 0), vec2(.44, 1)), box(vec2(e, .5), vec2(.54, 0), vec2(.62, 1))) * .85);
    }
    // The mirror image is already there; the tarmac covers it, least where water stands and where one looks along it.
    a = 1. - clamp(fres * mix(.40, 1.15, wetness), 0., .88);
    c *= mix(1., .55, wetness);
    if (plan > .5) { a = 1.; if (what.w > .5) c = vec3(1., .30, .05) * 1.3; }
  }
  else if (kind < 8.5) {                                  // signs, from the game's own sheets
    bool blade = kind < 7.5; vec2 cells = blade ? vec2(8, 2) : vec2(2, 8);
    vec2 cell = vec2(mod(what.y, cells.x), floor(what.y / cells.x)), q = (cell + vec2(uv.x, 1. - uv.y)) / cells;
    vec3 t = blade ? texture(blades, q).rgb : texture(wides, q).rgb;
    float buzz = what.w > .5 ? .25 + .75 * step(.3, noise(vec2(time * 9., what.y * 7.))) : 1.;
    c = t * t * (.4 + .6 * t) * 3.4 * what.z * buzz + t * l * .1;
  }
  else if (kind < 9.5) c = tint * what.y;
  else if (kind < 10.5) {                                 // the city behind
    vec2 g = m / vec2(2.4, 3.), id = floor(g), f = fract(g); float h = hash(id + floor(what.y * 2048.) / 2048. * 97.);
    float blur = clamp(max(fwidth(g.x), fwidth(g.y)) * 1.2, 0., 1.), pane = step(.18, f.x) * step(f.x, .8) * step(.28, f.y) * step(f.y, .8);
    c = tint * .12 + mix(vec3(1., .62, .30), vec3(.7, .95, 1.), step(.86, h)) * mix(step(.70, h) * pane, .10, blur) * .42;
  }
  else if (kind < 11.5) { if (length(uv - .5) > .5) discard; c = tint * (l + .03) * (.8 + .2 * step(.5, fract(atan(uv.y - .5, uv.x - .5) * 1.2732))); }
  else { float r = noise(at.xz * vec2(.7, .16) + time * vec2(.3, .1)); c = vec3(.008, .012, .02) + vec3(1., .55, .22) * pow(noise(vec2(at.z * .11, 3.)) * r, 4.) * .9; a = .93; }

  if (mirror < 0.) c *= .85;
  float thick = 1. - exp(-far * fog);
  c = mix(c, vec3(.060, .034, .020) + lights(eye + (at - eye) * .5) * .03, thick);
  colour = vec4(max(c, 0.), a);
}`;

/** Round soft lights: into the light map from above, and as halos in the haze. */
export const spotVertex = common + /* glsl */ `
layout(location = 0) in vec2 corner;
layout(location = 1) in vec4 place;     // xyz, radius
layout(location = 2) in vec3 rgb;
uniform mat4 viewProj;
uniform vec3 eye, right, up;
uniform vec4 area;                      // light map: corner, one over size
uniform float onMap;
out vec2 uv; flat out vec3 tint;
void main() {
  uv = corner * 2. - 1.; tint = rgb;
  if (onMap > .5) { vec2 p = (place.xz + uv * place.w - area.xy) * area.zw; gl_Position = vec4(p * 2. - 1., 0, 1); }
  else { vec3 p = place.xyz + (right * uv.x + up * uv.y) * place.w; gl_Position = viewProj * vec4(p - eye, 1); }
}`;
export const spotFragment = common + /* glsl */ `
in vec2 uv; flat in vec3 tint; out vec4 colour;
void main() { float d = clamp(1. - dot(uv, uv), 0., 1.); colour = vec4(tint * d * d * d, 0); }`;

/** Rain: thin quads that wrap round the eye. */
export const rainVertex = common + /* glsl */ `
layout(location = 0) in vec2 corner;
layout(location = 1) in vec4 seed;
uniform mat4 viewProj; uniform vec3 eye, right; uniform float time;
out float fade;
void main() {
  vec3 box = vec3(26, 18, 26), p = seed.xyz * box; p.y -= time * (9. + 4. * seed.w); p.x -= time * 1.2;
  p = mod(p - eye, box) - box * .5;
  float d = length(p); fade = smoothstep(13., 6., d) * smoothstep(.8, 2.5, d) * step(0., p.y + eye.y);
  p += right * (corner.x - .5) * .012 * (1. + d * .12) + vec3(.10, 1, 0) * (corner.y - .5) * (.35 + .3 * seed.w);
  gl_Position = viewProj * vec4(p, 1);
}`;
export const rainFragment = common + /* glsl */ `
in float fade; out vec4 colour; void main() { colour = vec4(vec3(.42, .38, .36) * fade * .34, 0); }`;

export const screenVertex = `#version 300 es
layout(location = 0) in vec2 corner; out vec2 uv; void main() { uv = corner; gl_Position = vec4(corner * 2. - 1., 0, 1); }`;
export const blurFragment = common + /* glsl */ `
in vec2 uv; uniform sampler2D picture; uniform vec2 step_; uniform float cut; out vec4 colour;
void main() {
  vec3 c = vec3(0); float w = 0.;
  for (int i = -4; i <= 4; i++) { float k = exp(-float(i * i) / 9.); vec3 t = min(texture(picture, uv + step_ * float(i)).rgb, 8.); c += k * t * smoothstep(cut, cut + .5, max(t.r, max(t.g, t.b)) + (cut > 0. ? 0. : 1.)); w += k; }
  colour = vec4(c / w, 1);
}`;
export const finalFragment = common + /* glsl */ `
in vec2 uv; uniform sampler2D picture, bloom, wideBloom; uniform float time, shown; out vec4 colour;
void main() {
  vec3 c = texture(picture, uv).rgb + texture(bloom, uv).rgb * .55 + texture(wideBloom, uv).rgb * .75;
  c = c * (2.51 * c + .03) / (c * (2.43 * c + .59) + .14);
  c = pow(clamp(c, 0., 1.), vec3(1. / 2.2));
  vec2 q = uv - .5; c *= 1. - .55 * smoothstep(.12, .75, dot(q, q) * 1.7);
  c += (hash(uv * vec2(1913., 1077.) + fract(time * 7.13) * 91.) - .5) * .025;
  colour = vec4(c * shown, 1);
}`;
