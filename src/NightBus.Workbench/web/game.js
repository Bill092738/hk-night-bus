// What serves the game itself: seeds, routes, assets, and what a street is made of.
import { h, svg, L, english, api, panes, say, issues, run, later, field, number, text, check, choose, ask, show } from "./base.js";
import { StreetMap, Colours } from "./map.js";
import { thumbnail, viewer } from "./model.js";

export const kinds = {
  stop: () => L("車站", "Stop"), major: () => L("大站", "Big stop"), left: () => L("左轉", "Left turn"), right: () => L("右轉", "Right turn"), signals: () => L("交通燈路口", "Traffic lights"), side: () => L("橫街", "Side street"), flyover: () => L("天橋路口", "Flyover"),
  footbridge: () => L("行人天橋", "Footbridge"), trunk: () => L("主幹道", "Trunk road"), expressway: () => L("快速公路", "Expressway"), wideend: () => L("寬路終點", "End of the wide road"), roundabout: () => L("迴旋處", "Roundabout"), interchange: () => L("轉車站", "Interchange"),
  tunnel: () => L("隧道入口", "Tunnel"), tunnelend: () => L("隧道出口", "End of the tunnel"), walled: () => L("圍城入口", "Walled block"), convenience: () => L("便利店", "Convenience store"), ramen: () => L("拉麵店", "Ramen bar"), izakaya: () => L("居酒屋", "Izakaya"), bakery: () => L("麵包店", "Bakery"),
  stairs: () => L("樓梯", "Stairs"), crossing: () => L("事件：行人衝過", "Event: people cross"), taxi: () => L("事件：的士壞車", "Event: stalled taxi"), works: () => L("事件：路面工程", "Event: road works"), dark: () => L("事件：停電", "Event: power cut"),
};
export const nameOf = p => [kinds[p.kind]?.() ?? p.kind, english ? p.english : p.name].filter(Boolean).join(" ");
const label = places => places.map(p => ({ ...p, words: (english ? p.english : p.name) || kinds[p.kind]?.() }));
/** The map wants names in the language of the page. */
export function shown(street) { return { ...street, places: label(street.places ?? []) }; }
const roads = { streets: () => L("只有街道", "Streets only"), trunk: () => L("主幹道", "Trunk road"), expressway: () => L("快速公路", "Expressway") };
/** From the seat, a little before the place, or standing on the pavement in front of it. */
const look = (d, p) => show({ seed: d.seed, route: d.route, at: Math.max(46, p.s - 35) });

let street, seed = Number(localStorage.seed) || 7;
async function load(n) { seed = Math.max(0, Math.floor(n) || 0); localStorage.seed = seed; street = await api("seed/" + seed); return street; }

// ---- seeds
let wish = {}, found = null, next = 1;
export async function seeds() {
  const map = new StreetMap({ pick: p => { map.go(p.s); say(`${nameOf(p)} · ${Math.round(p.s)} m`); } }), facts = h("div"), hits = h("div", { className: "list" });
  const input = h("input", { type: "number", min: 0, value: seed, onchange: e => go(Number(e.target.value)) });
  const go = run(async n => {
    await load(n); input.value = seed; map.set(shown(street));
    const f = street.facts, r = street.route;
    facts.replaceChildren(h("h3", {}, `${r.number} → ${english ? r.stops.at(-1).english : r.destination}`), h("dl", {}, [[L("全長", "Length"), `${f.length} m`], [L("車站", "Stops"), f.stops], [L("轉彎", "Turns"), f.turns], [L("道路", "Roads"), roads[f.road]() + (f.lanes ? L(`，每邊 ${f.lanes} 線`, `, ${f.lanes} lanes each way`) : "")], [L("樓房", "Houses"), f.houses], [L("招牌", "Signs"), f.signs], [L("有內部的店", "Shops with an inside"), f.shops], [L("模型件數", "Parts"), f.modules.toLocaleString()]].flatMap(([a, b]) => [h("dt", {}, a), h("dd", {}, b)])),
      h("h3", {}, L("沿途", "On the way")), h("div", { className: "list" }, map.places.filter(p => !["convenience", "ramen", "izakaya", "bakery", "stairs"].includes(p.kind)).map(p => h("button", { onclick: () => map.go(p.s), ondblclick: () => look(street, p) }, h("span", { className: "n" }, Math.round(p.s)), h("span", { className: "grow" }, nameOf(p))))));
    issues(street.problems, p => p.s != null && map.go(p.s), L("這條街通過所有檢查", "This street passes every check"));
  });
  const listed = () => hits.replaceChildren(...(found ?? []).map(x => h("button", { "aria-current": String(x.seed === seed), onclick: () => go(x.seed).then(listed) }, h("span", { className: "n" }, x.seed), h("span", { className: "grow" }, `${x.number} ${english ? x.english : x.destination}`), h("span", { className: "dim" }, `${(x.length / 1000).toFixed(1)} km`))));
  const search = run(async more => { say(L("搜尋中……", "Searching...")); const r = await api("find", { ...wish, from: more ? next : 1 }); found = more ? [...found, ...r.found] : r.found; next = r.next; listed(); say(L(`找到 ${found.length} 個，已看到種子 ${next - 1}`, `${found.length} found, looked at seeds up to ${next - 1}`)); });
  const any = [undefined, L("不限", "Any")], yes = k => choose(wish[k], [any, [true, L("有", "Yes")], [false, L("沒有", "No")]], v => wish[k] = v);
  panes([
    h("div", { className: "row" }, input, h("button", { onclick: () => go(seed - 1), title: L("上一個", "Previous") }, "−"), h("button", { onclick: () => go(seed + 1), title: L("下一個", "Next") }, "+"), h("button", { onclick: () => go(1 + Math.random() * 99999) }, L("隨機", "Random"))),
    h("h3", {}, L("找符合條件的種子", "Find a seed with")),
    field(L("道路", "Roads"), choose(wish.road, [any, ...Object.entries(roads).map(([k, f]) => [k, f()])], v => wish.road = v)), field(L("每邊車道", "Lanes"), choose(wish.lanes, [any, [2, "2"], [3, "3"]], v => wish.lanes = v)),
    field(L("迴旋處", "Roundabout"), yes("roundabout")), field(L("轉車站", "Interchange"), yes("interchange")), field(L("隧道", "Tunnel"), yes("tunnel")), field(L("天橋路口", "Flyover"), yes("flyover")), field(L("行人天橋", "Footbridge"), yes("footbridge")),
    field(L("轉彎", "Turns"), choose(wish.turns, [any, ...[1, 2, 3, 4].map(n => [n, String(n)])], v => wish.turns = v)), field(L("車站最少", "Stops, at least"), number(wish.minStops, v => wish.minStops = v ?? undefined, { min: 2, max: 12 })),
    h("div", { className: "row" }, h("button", { className: "main", onclick: () => search(false) }, L("搜尋", "Search")), h("button", { onclick: () => found && search(true) }, L("找更多", "More"))), hits],
    [h("div", { className: "bar" }, h("button", { className: "main", onclick: () => show({ seed, at: null }) }, L("在遊戲開啟", "Open in the game")), h("button", { onclick: () => { edit(street, `N${seed}`); location.hash = "routes"; } }, L("以此建立線路", "Make a route from it")), h("span", { className: "dim" }, L("拖動移動，滾輪縮放，雙擊右邊的項目在遊戲裏看", "Drag, scroll to zoom; double-click an entry on the right to see it in the game"))), map.canvas], facts);
  listed(); await go(seed);
}

// ---- structure
let sought = "", kind = "";
export async function structure() {
  if (!street || street.seed !== seed) { say(L("載入中……", "Loading...")); await load(seed); }
  const map = new StreetMap({ pick: p => pick(p) }), list = h("div", { className: "list" }), detail = h("div");
  const pick = p => { map.go(p.s); detail.replaceChildren(h("h3", {}, nameOf(p)), h("dl", {}, h("dt", {}, L("位置", "At")), h("dd", {}, `${p.s.toFixed(1)} m`), p.side ? [h("dt", {}, L("哪一邊", "Side")), h("dd", {}, p.side < 0 ? L("左", "Left") : L("右", "Right"))] : null), h("p", {}, h("button", { className: "main", onclick: () => look(street, p) }, L("坐車經過這裏", "Ride past it"))), ...p.side ? [ h("button", { onclick: () => show({ seed: street.seed, route: street.route, eye: [p.s, -p.side * 1.6, 1.7], yaw: p.side * 90 }) }, L("站在對面看", "Stand opposite"))] : []); };
  const fill = () => {
    const t = sought.toLowerCase(), hits = map.places.filter(p => (!kind || p.kind === kind) && (!t || nameOf(p).toLowerCase().includes(t) || (p.name + p.english).toLowerCase().includes(t)));
    map.places.forEach(p => p.on = !!(kind || t) && hits.includes(p)); map.draw();
    list.replaceChildren(h("p", { className: "dim", style: "padding:0 10px" }, L(`${hits.length} 處`, `${hits.length} places`)), ...hits.map(p => h("button", { onclick: () => pick(p) }, h("span", { className: "n" }, Math.round(p.s)), h("span", { className: "grow" }, nameOf(p)), p.side ? h("span", { className: "dim" }, p.side < 0 ? L("左", "left") : L("右", "right")) : null)));
  };
  const open = run(async () => { map.set(shown(street)); fill(); issues(street.problems, p => p.s != null && map.go(p.s), L("這條街通過所有檢查", "This street passes every check")); });
  const present = [...new Set(street.places.map(p => p.kind))];
  panes([
    field(L("種子", "Seed"), number(seed, run(async v => { await load(v); await structure(); }), { min: 0 })),
    field(L("類型", "Kind"), choose(kind, [["", L("全部", "All")], ...Object.keys(kinds).filter(k => present.includes(k) || k === kind).map(k => [k, kinds[k]()])], v => { kind = v; fill(); })),
    field(L("名稱", "Name"), h("input", { type: "search", value: sought, oninput: e => { sought = e.target.value; fill(); } })), list],
    map.canvas, [detail, h("h3", {}, L("成批檢查", "Check many")), h("p", { className: "dim" }, L("由這個種子起檢查一批街道，列出有問題的。", "Checks a run of streets from this seed on and lists those with problems.")), h("button", { onclick: run(async () => {
      const bad = []; const from = seed;
      for (let i = 0; i < 25; i++) { say(L(`檢查種子 ${from + i}（${i + 1}/25）……`, `Checking seed ${from + i} (${i + 1} of 25)...`)); const d = await api("seed/" + (from + i)); bad.push(...d.problems.map(p => ({ ...p, zh: `種子 ${d.seed}：${p.zh}`, en: `seed ${d.seed}: ${p.en}`, seed: d.seed }))); }
      issues(bad, run(async p => { await load(p.seed); await structure(); }), L("25 條街全部通過", "All 25 streets pass"));
    }) }, L("檢查 25 條街", "Check 25 streets"))]);
  await open();
}

// ---- routes
let draft = null, id = null, dirty = false, picked = null, plan = null;
export const unsaved = () => dirty;
const copy = o => JSON.parse(JSON.stringify(o));
function edit(d, name) { if (dirty && !confirm(L("放棄未儲存的線路？", "Discard the route that is not saved?"))) return false; draft = { name, seed: d.seed, route: copy(d.route) }; id = null; dirty = true; picked = null; plan = null; return true; }
export const keep = run(async () => {
  if (!draft) return;
  if (!id) { const a = await ask(L("儲存線路", "Save the route"), [{ name: L("檔案名稱", "File name"), id: true, value: draft.name.toLowerCase().replace(/[^a-z0-9-]/g, "") }]); if (!a) return; id = a[0]; }
  await api("routes/" + id, draft, "PUT"); dirty = false; say(L(`已儲存 routes/${id}.json`, `Saved routes/${id}.json`)); if (location.hash === "#routes") routes(true);
});

const T = {
  stop: { list: "stops", make: at => ({ at, name: "新站", english: "New Stop", shelter: false }), step: 1, fields: r => [["name", L("中文名", "Chinese name"), "text"], ["english", L("英文名", "English name"), "text"], ["shelter", L("候車亭", "Shelter"), "check"], ["major", L("大站", "Big stop"), "check"]] },
  junction: { list: "junctions", make: at => ({ at, name: "新街", english: "New Street", left: true, right: true, signals: true, turn: "None" }), step: 3, fields: r => [["name", L("中文名", "Chinese name"), "text"], ["english", L("英文名", "English name"), "text"], ["left", L("左邊有街", "Street on the left"), "check"], ["right", L("右邊有街", "Street on the right"), "check"], ["signals", L("交通燈", "Traffic lights"), "check"], ["turn", L("巴士轉彎", "The bus turns"), [["None", L("直行", "No")], ["Left", L("左轉", "Left")], ["Right", L("右轉", "Right")]]], ["flyover", L("上方有天橋", "Flyover above"), "check"]] },
  happening: { list: "happenings", make: at => ({ kind: "Crossing", at }), step: 1, fields: r => [["kind", L("事件", "Event"), [["Crossing", kinds.crossing()], ["Taxi", kinds.taxi()], ["Works", kinds.works()], ["Dark", kinds.dark()]]]] },
  footbridge: { list: "footbridges", make: at => at, step: 1.5, fields: () => [] },
};
const marks = { From: "from", To: "to", Interchange: "interchange", TunnelFrom: "tunnelFrom", TunnelTo: "tunnelTo" };

/** All that can be dragged along the route: where it is, how to move it, what it is called. */
function items(r) {
  const out = [];
  for (const [type, t] of Object.entries(T)) (r[t.list] ?? []).forEach((o, i) => out.push({ type, i, at: type === "footbridge" ? o : o.at, step: t.step, fixed: type === "stop" && i === 0, name: type === "footbridge" ? kinds.footbridge() : type === "happening" ? kinds[o.kind.toLowerCase()]?.() : english ? o.english : o.name, colour: { stop: "#d33", junction: "#a50", happening: "#b0a", footbridge: "#777" }[type], move: v => { if (type === "footbridge") r[t.list][i] = v; else if (type === "stop" && r.highway?.interchange === o.at) r.highway.interchange = o.at = v; else o.at = v; } }));
  const w = r.highway;
  if (w) for (const k of Object.values(marks)) if (w[k] || k === "from" || k === "to") out.push({ type: "wide", key: k, at: w[k], step: 3, name: { from: L("寬路起", "Wide from"), to: L("寬路止", "Wide to"), interchange: kinds.interchange(), tunnelFrom: kinds.tunnel(), tunnelTo: kinds.tunnelend() }[k], colour: "#26c", move: v => { if (k === "interchange") for (const s of r.stops) if (s.at === w.interchange) s.at = v; w[k] = v; if (k === "to") r.walledFrom = v; } });
  if (!w) out.push({ type: "walled", at: r.walledFrom, step: 3, name: kinds.walled(), colour: "#777", move: v => r.walledFrom = v });
  return out.sort((a, b) => a.at - b.at);
}
const same = (a, b) => a && b && a.type === b.type && a.i === b.i && a.key === b.key;

export async function routes(quiet) {
  const saved = await api("routes"), map = new StreetMap({ pick: p => map.go(p.s) }), strip = h("div", { className: "strip" }), props = h("div");
  const ask4 = later(run(async (fit) => { if (!draft) return; const now = draft, d = await api("route", draft); if (now !== draft) return; if (d.path) { plan = d; map.set(shown(d), !fit); } issues(d.problems.map(p => ({ ...p, s: p.s })), p => p.s != null && map.go(p.s), L("線路可用", "The route can be built")); }), 250);
  const changed = (redraw = true) => { dirty = true; if (redraw) { draw(); form(); } ask4(); };

  function draw() {
    if (!draft) { strip.replaceChildren(); return; }
    const r = draft.route, all = items(r), k = Math.max(.5, (strip.clientWidth - 40) / r.length), W = r.length * k + 40, X = s => 20 + s * k, rows = [-99, -99, -99, -99, -99];
    const s = svg("svg", { width: W, height: 132 }, svg("rect", { x: X(0), y: 100, width: 108 * k, height: 8, fill: "#3a7ca5" }), svg("rect", { x: X(108), y: 100, width: (r.walledFrom - 108) * k, height: 8, fill: "#b08d57" }), svg("rect", { x: X(r.walledFrom), y: 100, width: (r.length - r.walledFrom) * k, height: 8, fill: "#777" }), r.highway ? svg("rect", { x: X(r.highway.from), y: 98, width: (r.highway.to - r.highway.from) * k, height: 12, fill: "#26c" }) : null);
    for (let m = 0; m <= r.length; m += 100) s.append(svg("text", { x: X(m), y: 124, "text-anchor": "middle", opacity: .6 }, String(m)));
    for (const it of all) {
      const x = X(it.at), wide = 14 + it.name.length * (english ? 6.5 : 11.5); let row = rows.findIndex(e => e < x - 4); if (row < 0) row = rows.indexOf(Math.min(...rows)); rows[row] = x + wide;
      const g = svg("g", { class: "item" + (it.fixed ? " fixed" : ""), tabindex: 0, role: "button", "aria-label": `${it.name} ${it.at} m`, transform: `translate(${x} 0)` }, svg("line", { x1: 0, x2: 0, y1: 14 + row * 17, y2: 106, stroke: it.colour, "stroke-width": same(it, picked) ? 3 : 1 }), svg("circle", { cx: 0, cy: 10 + row * 17, r: same(it, picked) ? 6 : 4.5, fill: it.colour }), svg("text", { x: 8, y: 14 + row * 17, "font-weight": same(it, picked) ? 700 : 400 }, it.name));
      let from = null, at = it.at;
      g.onpointerdown = e => { picked = it; form(); g.setPointerCapture(e.pointerId); if (!it.fixed) from = e.clientX; };
      g.onpointermove = e => { if (from == null) return; const raw = it.at + (e.clientX - from) / k; at = Math.max(0, Math.min(r.length, Math.round(raw / it.step) * it.step)); g.setAttribute("transform", `translate(${X(at)} 0)`); say(`${it.name} ${at} m`); };
      g.onpointerup = () => { const move = from != null && at !== it.at; from = null; if (move) { it.move(at); it.at = at; order(); changed(); } else { map.go(it.at); draw(); } };
      g.onkeydown = e => { const d = { ArrowLeft: -1, ArrowRight: 1 }[e.key]; if (d && !it.fixed) { e.preventDefault(); picked = it; it.move(it.at + d * it.step * (e.shiftKey ? 10 : 1)); order(); changed(); strip.querySelector("g.item circle[r='6']")?.parentNode.focus(); } if (e.key === "Enter") { picked = it; form(); draw(); } };
      s.append(g);
    }
    strip.replaceChildren(s);
  }
  /** The game wants them in order. */
  function order() { const r = draft.route, chosen = picked && T[picked.type] ? r[T[picked.type].list][picked.i] : null; for (const l of ["stops", "junctions", "happenings"]) r[l]?.sort((a, b) => a.at - b.at); r.footbridges?.sort((a, b) => a - b); if (chosen != null) picked = { ...picked, i: r[T[picked.type].list].indexOf(chosen) }; }
  function form() {
    if (!draft) { props.replaceChildren(h("p", { className: "dim" }, L("由左邊選擇或建立一條線路。", "Choose or make a route on the left."))); return; }
    const r = draft.route, w = r.highway, set = (o, k, again) => v => { if (v === false && !["left", "right", "signals", "shelter"].includes(k)) delete o[k]; else o[k] = v; changed(again ?? true); };
    const input = (o, [k, words, t]) => field(words, t === "text" ? text(o[k], set(o, k)) : t === "check" ? check(o[k], set(o, k)) : t === "number" ? number(o[k], set(o, k)) : choose(o[k] ?? t[0][0], t, set(o, k)));
    const it = items(r).find(x => same(x, picked)), out = [];
    if (it) {
      out.push(h("h3", {}, it.name), field(L("位置（米）", "At (metres)"), number(it.at, v => { it.move(v ?? 0); order(); changed(); }, { step: it.step, disabled: it.fixed })));
      if (T[it.type] && it.type !== "footbridge") out.push(...T[it.type].fields(r).map(f => input(r[T[it.type].list][it.i], f)));
      if (T[it.type] && !it.fixed) out.push(h("button", { onclick: () => { r[T[it.type].list].splice(it.i, 1); picked = null; changed(); } }, L("移除", "Remove")));
      out.push(h("p", {}, h("button", { onclick: () => plan && show({ ...draft, name: undefined, at: Math.max(46, it.at - 35) }) }, L("在遊戲裏看這裏", "See it in the game"))));
    }
    out.push(h("h3", {}, L("線路", "Route")), field(L("名稱", "Name"), text(draft.name, v => { draft.name = v; dirty = true; })), field(L("種子（樓房）", "Seed (houses)"), number(draft.seed, v => { draft.seed = Math.max(0, v ?? 0); changed(); }, { min: 0 })), input(r, ["number", L("路線號碼", "Number"), "text"]), input(r, ["destination", L("目的地", "Destination"), "text"]), input(r, ["length", L("全長", "Length"), "number"]), w ? null : input(r, ["walledFrom", L("圍城起點", "Walled block from"), "number"]));
    out.push(h("h3", {}, L("寬路", "Wide road")), field(L("種類", "Kind"), choose(w ? w.level ? "trunk" : "expressway" : "", [["", L("沒有", "None")], ["trunk", kinds.trunk()], ["expressway", kinds.expressway()]], v => {
      if (!v) delete r.highway; else if (w) { if (v === "trunk") w.level = true; else delete w.level; }
      // Between the old town and the walled block, long enough for its ramps; what comes after it moves back.
      else { const from = Math.max(168, r.walledFrom), need = v === "trunk" ? 240 : 600; for (const s of r.stops) if (s.at > r.walledFrom) s.at += from + need - r.walledFrom; r.length += from + need - r.walledFrom; r.walledFrom = from + need; r.highway = { from, to: from + need, lanes: 2, ...(v === "trunk" ? { level: true } : {}) }; }
      picked = null; changed();
    })));
    if (w) {
      out.push(field(L("每邊車道", "Lanes each way"), choose(w.lanes ?? 2, [[2, "2"], [3, "3"]], set(w, "lanes"))), input(w, ["name", L("中文名", "Chinese name"), "text"]), input(w, ["english", L("英文名", "English name"), "text"]), input(w, ["number", L("公路號碼", "Number on the shield"), "number"]), input(w, ["roundFrom", L("起點迴旋處", "Roundabout at its start"), "check"]), input(w, ["roundTo", L("終點迴旋處", "Roundabout at its end"), "check"]));
      const middle = Math.round((w.from + w.to) / 6) * 3;
      out.push(field(kinds.interchange(), check(w.interchange, on => { if (on) { w.interchange = middle; r.stops.push({ at: middle, name: "轉車站", english: "Interchange", shelter: true }); order(); } else { r.stops = r.stops.filter(s => s.at !== w.interchange); delete w.interchange; } picked = null; changed(); })), field(L("隧道", "Tunnel"), check(w.tunnelTo, on => { if (on) { w.tunnelFrom = middle - 45; w.tunnelTo = middle + 45; } else { delete w.tunnelFrom; delete w.tunnelTo; } picked = null; changed(); })));
    }
    props.replaceChildren(...out.filter(Boolean));
  }
  const add = type => () => { const t = T[type], r = draft.route, near = picked ? picked.at ?? r.length / 2 : (map.current ?? r.length / 2), at = Math.round((near + 80) / t.step) * t.step; (r[t.list] ??= []).push(t.make(at)); picked = { type, i: r[t.list].length - 1 }; order(); changed(); };
  const start = d => { map.set(null); draw(); form(); ask4(true); };
  panes([
    h("h3", {}, L("已儲存", "Saved")), saved.length ? h("div", { className: "list" }, saved.map(s => h("button", { "aria-current": String(s.id === id), onclick: () => { if (s.error) return say(L(s.error.zh, s.error.en), "bad"); if (dirty && !confirm(L("放棄未儲存的線路？", "Discard the route that is not saved?"))) return; draft = { name: s.name, seed: s.seed, route: copy(s.route) }; id = s.id; dirty = false; picked = null; routes(); } }, h("span", { className: "grow" }, s.name || s.id), h("span", { className: "dim" }, s.error ? L("讀不到", "unreadable") : s.route.number)))) : h("p", { className: "dim" }, L("還沒有。線路存在 routes/ 資料夾，故事的場景可以取用；玩家在遊戲裏看不到。", "None yet. They are kept in routes/, for the scenes of stories to take; players do not see them.")),
    h("h3", {}, L("建立", "Make one")), h("div", { className: "row" }, h("button", { onclick: run(async () => { const a = await ask(L("由種子複製", "Copy from a seed"), [{ name: L("種子", "Seed"), value: seed }]); if (a && edit(await api("seed/" + (Number(a[0]) || 1)), `N${Number(a[0]) || 1}`)) routes(); }) }, L("由種子複製", "Copy a seed")), h("button", { onclick: run(async () => { const words = await api("words"); if (edit({ seed: 28, route: words.fallback }, L("新線路", "New route"))) routes(); }) }, L("空白（N28）", "Plain (N28)"))),
    draft ? [h("h3", {}, L("加入", "Add")), h("div", { className: "row", style: "flex-wrap:wrap" }, h("button", { onclick: add("stop") }, L("車站", "Stop")), h("button", { onclick: add("junction") }, L("路口", "Junction")), h("button", { onclick: add("happening") }, L("事件", "Event")), h("button", { onclick: add("footbridge") }, L("行人天橋", "Footbridge")))] : null],
    [h("div", { className: "bar" }, h("button", { className: "main", disabled: !draft, onclick: keep }, L("儲存", "Save")), h("button", { disabled: !draft, onclick: () => { id = null; keep(); } }, L("另存", "Save as")), h("button", { disabled: !draft, onclick: () => show({ seed: draft.seed, route: draft.route }) }, L("在遊戲開啟", "Open in the game")), h("span", { className: "dim" }, draft ? `${id ? `routes/${id}.json` : L("未儲存", "not saved")}${dirty ? " *" : ""}` : "")), map.canvas, strip], props);
  if (draft) start(); else { form(); if (!quiet) say(""); }
}

// ---- assets
let assetList = null, filter = { part: "modules", words: "", type: "", mark: "", sort: "name" }, open = null, last = null;
const fixes = { fix: () => L("待修改", "To fix"), improve: () => L("待提升", "To improve") };
export async function assets() {
  assetList ??= await api("assets");
  const grid = h("div", { className: "grid" }), side = h("div"), count = h("span", { className: "dim" });
  const kb = b => b > 1e6 ? `${(b / 1e6).toFixed(1)} MB` : `${Math.ceil(b / 1e3)} kB`;
  const seen = new IntersectionObserver(es => es.forEach(async e => { if (!e.isIntersecting) return; seen.unobserve(e.target); const a = e.target.asset; try { e.target.src = a.triangles != null ? await thumbnail(a) : "/files/" + a.file; } catch { e.target.alt = L("畫不出", "cannot be drawn"); } }), { root: grid, rootMargin: "200px" });
  const fill = () => {
    const t = filter.words.toLowerCase(), hits = assetList[filter.part].filter(a => (!t || a.name.includes(t) || (a.tags ?? []).some(x => x.includes(t)) || (a.review?.note ?? "").toLowerCase().includes(t)) && (!filter.type || a.type === filter.type) && (!filter.mark || (filter.mark === "any" ? a.review : a.review?.mark === filter.mark)));
    hits.sort({ name: (a, b) => a.name < b.name ? -1 : 1, bytes: (a, b) => b.bytes - a.bytes, triangles: (a, b) => (b.triangles ?? 0) - (a.triangles ?? 0), priority: (a, b) => (a.review?.priority ?? 9) - (b.review?.priority ?? 9) }[filter.sort]);
    count.textContent = L(`${hits.length} 個`, `${hits.length}`); seen.disconnect();
    grid.replaceChildren(...hits.map(a => { const i = h("img", { className: "pic", alt: "", loading: "lazy" }); i.asset = a; seen.observe(i); return h("button", { className: "card", "aria-current": String(open === a), title: a.name, onclick: e => { grid.querySelector("[aria-current=true]")?.setAttribute("aria-current", "false"); e.currentTarget.setAttribute("aria-current", "true"); pick(a); } }, i, h("span", {}, a.name), h("span", { className: "dim" }, a.triangles != null ? L(`${a.triangles.toLocaleString()} 面`, `${a.triangles.toLocaleString()} tris`) : kb(a.bytes)), a.review ? h("span", { className: "tag " + (a.review.mark === "fix" ? "bad" : "warn") }, fixes[a.review.mark]()) : null); }));
  };
  const pick = a => {
    open = a; last?.close(); last = null; let pic;
    if (a.triangles != null) { last = viewer(a); pic = last.canvas; } else pic = h("img", { className: "view", src: "/files/" + a.file, alt: a.name, style: "cursor:default" });
    const r = { mark: a.review?.mark ?? "", priority: a.review?.priority ?? 2, note: a.review?.note ?? "" };
    const save = run(async () => { a.review = (await api("review/" + a.id, r, "PUT")).review; fill(); say(L("已記入 art/review.json", "Noted in art/review.json")); });
    const jump = n => () => { filter = { ...filter, part: n.startsWith("textures/") ? "textures" : "modules", words: "", type: "", mark: "" }; open = assetList[filter.part].find(x => x.id === n); assets(); };
    const uses = a.materials ? [...new Set(Object.values(a.materials).map(m => m.file).filter(Boolean))].map(f => "textures/" + f.replace(/\.\w+$/, "")) : (a.users ?? []).map(n => "modules/" + n);
    side.replaceChildren(...[pic, h("h3", {}, L("標記", "Mark")), h("div", { className: "row" }, choose(r.mark, [["", L("沒有", "None")], ["fix", fixes.fix()], ["improve", fixes.improve()]], v => { r.mark = v; save(); }), choose(r.priority, [[1, L("優先", "Soon")], [2, L("一般", "Some time")], [3, L("有空才做", "Perhaps")]], v => { r.priority = v; if (r.mark) save(); })),
      h("textarea", { rows: 3, placeholder: L("要改甚麼", "What should change"), value: r.note, onchange: e => { r.note = e.target.value; if (r.mark) save(); else say(L("先選擇待修改或待提升，備註才會記下", "Choose a mark first, or the note is not kept"), "warn"); } }),
      h("h3", {}, a.name), h("dl", {}, [[L("檔案", "File"), "assets/" + a.file], [L("大小", "Bytes"), kb(a.bytes)], ...(a.triangles != null ? [[L("三角形", "Triangles"), a.triangles.toLocaleString()], [L("尺寸", "Size"), a.size.map(v => v.toFixed(2)).join(" × ") + " m"], [L("種類", "Type"), [a.type, a.tier].filter(Boolean).join(" · ")], [L("標籤", "Tags"), a.tags.join(", ")]] : []), ...(a.licence ? [[L("授權", "Licence"), a.licence.license], [L("作者", "Author"), a.licence.author], [L("來源", "Source"), a.licence.source]] : [])].flatMap(([x, y]) => [h("dt", {}, x), h("dd", {}, y)])),
      uses.length ? [h("h3", {}, a.materials ? L("用到的貼圖", "Textures it takes") : L("用到它的模型", "Models that take it")), h("div", { className: "list" }, uses.map(u => h("button", { onclick: jump(u) }, h("span", { className: "grow" }, u.split("/")[1]))))] : a.materials ? null : h("p", { className: "dim" }, L("沒有模型直接用它；由遊戲程式使用。", "No model takes it directly; the game itself does."))].flat().filter(Boolean));
  };
  const types = [...new Set(assetList.modules.map(a => a.type).filter(Boolean))].sort(), marked = [...assetList.modules, ...assetList.textures].filter(a => a.review).length;
  panes([
    field(L("部分", "Part"), choose(filter.part, [["modules", L(`模型（${assetList.modules.length}）`, `Models (${assetList.modules.length})`)], ["textures", L(`貼圖（${assetList.textures.length}）`, `Textures (${assetList.textures.length})`)]], v => { filter = { ...filter, part: v, type: "" }; assets(); })),
    field(L("搜尋", "Search"), h("input", { type: "search", value: filter.words, placeholder: L("名稱、標籤、備註", "name, tag, note"), oninput: e => { filter.words = e.target.value; fill(); } })),
    filter.part === "modules" ? field(L("種類", "Type"), choose(filter.type, [["", L("全部", "All")], ...types], v => { filter.type = v; fill(); })) : null,
    field(L("標記", "Mark"), choose(filter.mark, [["", L("不限", "Any")], ["any", L("有標記", "Marked")], ["fix", fixes.fix()], ["improve", fixes.improve()]], v => { filter.mark = v; fill(); })),
    field(L("排序", "Sort by"), choose(filter.sort, [["name", L("名稱", "Name")], ["bytes", L("檔案大小", "File size")], ["triangles", L("三角形", "Triangles")], ["priority", L("優先次序", "Priority")]], v => { filter.sort = v; fill(); })), h("p", {}, count),
    h("p", { className: "dim" }, L("標記和備註存在 art/review.json。模型本身在 blender/ 裏修改。", "Marks and notes are kept in art/review.json. The models themselves are changed in blender/."))], grid, side);
  fill(); if (open) pick(open); say(L(`共有 ${marked} 個標記`, `${marked} marked in all`));
}
