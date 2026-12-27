// What serves the stories. script.txt stays the one truth: a card is one line of it, so both ways of writing are the same text.
import { h, svg, L, english, api, panes, say, issues, run, later, field, number, text, check, choose, ask, show, watch } from "./base.js";
import { StreetMap } from "./map.js";
import { shown } from "./game.js";

const Main = "script.txt", Others = { en: "script.en.txt", yue: "script.yue.txt" };
let words = null, list = [], doc = null, wrong = [], report = null, mode = localStorage.mode ?? "cards", langs = new Set((localStorage.langs ?? "").split(",").filter(Boolean)), textOf = Main, at = 0;
/** doc: {id, base, saved, json, scripts: {file: [lines]}, past, future} */

// ---- one line
const size = s => [...s].reduce((n, c) => n + (/[\u2e80-\uffef]/.test(c) ? 1 : .55), 0);
const isName = s => s.length > 0 && size(s) <= 8 && !/\p{P}/u.test(s) && (!/\s/.test(s) || s.split(" ").every(w => /^\p{Lu}/u.test(w)));
export function read(raw) {
  const s = raw.trim().replace(/^[\u3000\ufeff]+|[\u3000\ufeff]+$/g, "");
  if (!s) return { type: "blank" };
  if (s[0] === "#") return { type: "note", text: s.slice(1).trim() };
  if (s[0] === "*") { const [a, ...b] = s.slice(1).split("->"); return { type: "choice", text: a.trim(), to: b.join("->").trim() }; }
  if (s.startsWith("==")) return { type: "label", name: s.replace(/^[= ]+|[= ]+$/g, "") };
  if (s[0] === "@") { const [name, ...args] = s.slice(1).split(/\s+/); return { type: "command", name, args: name === "title" ? [s.slice(6).trim()] : args }; }
  if (s[0] === "\\") return { type: "say", who: "", text: s.slice(1), plain: true };
  const c = s.search(/[：:]/), who = c > 0 ? s.slice(0, c) : "";
  return who && isName(who) ? { type: "say", who, text: s.slice(c + 1).trim(), colon: s[c] } : { type: "say", who: "", text: s };
}
export function write(o) {
  const one = t => (t ?? "").replace(/\s*\n\s*/g, " ").trim();
  switch (o.type) {
    case "blank": return "";
    case "note": return "# " + one(o.text);
    case "choice": return "* " + one(o.text) + (o.to ? " -> " + o.to : "");
    case "label": return `== ${one(o.name)} ==`;
    case "command": return "@" + [o.name, ...o.args].filter(a => a !== "").join(" ");
    default: { const t = one(o.text); if (o.who) return o.who + (o.colon ?? (/^[\x00-\x7f]*$/.test(o.who) ? ": " : "：")) + (o.colon === ":" ? " " : "") + t; return o.plain || /^[#*@=\\]/.test(t) || read(t).who ? "\\" + t : t; }
  }
}
const counts = l => !["blank", "note"].includes(read(l).type);

// ---- the text and its translations: what is done to one is done to all
const main = () => doc.scripts[Main];
/** Which line of a translation belongs to a line of the script, or -1. */
function partner(file, i) { const n = main().slice(0, i + 1).filter(counts).length; if (!counts(main()[i])) return -1; let k = 0; return doc.scripts[file].findIndex(l => counts(l) && ++k === n); }
function aligned(file) { const a = main().filter(counts), b = doc.scripts[file]?.filter(counts); return !!b && a.length === b.length && a.every((l, i) => read(l).type === read(b[i]).type); }
const together = () => Object.values(Others).filter(f => doc.scripts[f] && aligned(f));

function remember() { doc.past.push(JSON.stringify(doc.scripts)); if (doc.past.length > 200) doc.past.shift(); doc.future = []; doc.saved = false; }
function back(from, to) { if (!doc?.[from].length) return; doc[to].push(JSON.stringify(doc.scripts)); doc.scripts = JSON.parse(doc[from].pop()); doc.saved = false; changed(); }
function set(i, o) {
  remember(); const files = together(), t = write(o), where = files.map(f => partner(f, i)), before = read(main()[i]); main()[i] = t;
  // Directions, labels and where a choice leads are the same in every language.
  files.forEach((f, n) => { if (where[n] < 0) return; const l = doc.scripts[f], old = read(l[where[n]]); if (o.type === "label" || o.type === "command" && o.name !== "title") l[where[n]] = t; else if (o.type === "choice" && old.type === "choice") l[where[n]] = write({ ...old, to: o.to }); });
  // A renamed label takes along whatever leads to it.
  if (before.type === "label" && o.type === "label" && before.name !== o.name) for (const f of [Main, ...files]) doc.scripts[f] = doc.scripts[f].map(l => { const q = read(l); if (q.type === "choice" && q.to === before.name) return write({ ...q, to: o.name }); if (q.type === "command" && (q.name === "goto" && q.args[0] === before.name || q.name === "if" && q.args.at(-1) === before.name)) return write({ ...q, args: [...q.args.slice(0, -1), o.name] }); return l; });
}
function insert(i, line) {
  remember(); const files = counts(line) ? together() : [], n = main().slice(0, i + 1).filter(counts).length;
  for (const f of files) { let k = 0; const l = doc.scripts[f], p = n ? l.findIndex(x => counts(x) && ++k === n) : -1; l.splice(p + 1 || l.findIndex(counts), 0, line); }
  main().splice(i + 1, 0, line);
}
function remove(i) { remember(); for (const f of together()) { const p = partner(f, i); if (p >= 0) doc.scripts[f].splice(p, 1); } main().splice(i, 1); }
function move(i, to) {
  if (to === i || to === i + 1) return; remember();
  // Taken out and put back in front of the same neighbour.
  const files = counts(main()[i]) ? together() : [], next = main().slice(to).findIndex(counts), goal = next < 0 ? -1 : to + next;
  const jobs = files.map(f => [doc.scripts[f], partner(f, i), goal < 0 ? doc.scripts[f].length : partner(f, goal)]);
  for (const [l, a, b] of [[main(), i, to], ...jobs]) { const [x] = l.splice(a, 1); l.splice(b > a ? b - 1 : b, 0, x); }
}

// ---- files
const manuscript = () => Object.fromEntries([["story.json", doc.json], ...Object.entries(doc.scripts).map(([f, l]) => [f, l.join("\n") + "\n"])]);
const split = t => t.replace(/\r/g, "").replace(/\n$/, "").split("\n");
export const unsaved = () => !!doc && !doc.saved;
function take(s) { doc = { id: s.id, base: s.base, saved: true, json: s.files["story.json"], scripts: Object.fromEntries(Object.entries(s.files).filter(([f]) => f !== "story.json").map(([f, t]) => [f, split(t)])), past: [], future: [] }; localStorage.story = s.id; wrong = []; report = null; at = 0; if (!doc.scripts[textOf]) textOf = Main; }
async function ready() { words ??= await api("words"); list = await api("stories"); if (!doc) { const id = list.find(s => s.id === localStorage.story)?.id ?? list[0]?.id; if (id) take(await api("stories/" + id)); } }
const open = run(async id => { if (unsaved() && !confirm(L("放棄未儲存的修改？", "Discard changes that are not saved?"))) return; take(await api("stories/" + id)); redraw(); });
export const keep = run(async () => { if (!doc) return; const s = await api("stories/" + doc.id, { files: manuscript(), base: doc.base }, "PUT"); doc.base = s.base; doc.json = s.files["story.json"]; doc.saved = true; bar(); say(L("已儲存", "Saved")); await examine(); });
const create = run(async () => { const a = await ask(L("新故事", "New story"), [{ name: L("資料夾名稱", "Folder"), id: true }, { name: L("標題", "Title") }]); if (!a) return; if (unsaved() && !confirm(L("放棄未儲存的修改？", "Discard changes that are not saved?"))) return; take(await api("stories/" + a[0], { title: a[1] })); redraw(); });

async function examine() {
  if (!doc) return; const mine = doc; let r; try { r = await api(`stories/${doc.id}/check`, { files: manuscript() }); } catch (e) { say(e.message, "bad"); return; }
  if (mine !== doc) return; report = r; wrong = r.problems;
  const extra = [...(r.notes ?? []).map(p => ({ ...p, line: p.line ?? (Number(/(\d+)/.exec(p.en.split("line ")[1] ?? "")?.[1]) || null), file: Main, soft: true }))];
  for (const [code, lines] of Object.entries(r.silent ?? {})) if (lines.length) extra.push({ soft: true, file: Main, line: lines[0], zh: `${{ yue: "粵語", cmn: "國語", en: "英語" }[code]}有 ${lines.length} 句未有配音（第 ${lines.slice(0, 12).join("、")}${lines.length > 12 ? "……" : ""} 行）`, en: `${{ yue: "Cantonese", cmn: "Mandarin", en: "English" }[code]}: ${lines.length} lines are not recorded (line ${lines.slice(0, 12).join(", ")}${lines.length > 12 ? "..." : ""})` });
  const same = doc.scripts[Others.en] && aligned(Others.en) ? main().map((l, i) => [l, i]).filter(([l, i]) => { const o = read(l); return ["say", "choice"].includes(o.type) && /[\u3400-\u9fff]/.test(read(doc.scripts[Others.en][partner(Others.en, i)]).text ?? ""); }).map(([, i]) => i + 1) : [];
  if (same.length) extra.push({ soft: true, file: Main, line: same[0], zh: `有 ${same.length} 句未譯成英文（第 ${same.slice(0, 12).join("、")} 行）`, en: `${same.length} lines are not in English yet (line ${same.slice(0, 12).join(", ")})` });
  issues([...r.problems, ...extra], go, r.seconds ? L(`故事沒有錯誤，長 ${(r.seconds[0] / 60).toFixed(1)} 至 ${(r.seconds[1] / 60).toFixed(1)} 分鐘`, `No mistakes; it takes ${(r.seconds[0] / 60).toFixed(1)} to ${(r.seconds[1] / 60).toFixed(1)} minutes`) : undefined);
  marks();
}
const examineSoon = later(examine, 700);
const go = p => { if (p.file === "story.json" || /^場景 /.test(p.zh)) { location.hash = "scenes"; return; } if (p.line == null) return; if (p.file && p.file !== textOf && doc.scripts[p.file]) { textOf = p.file; if (mode === "cards") mode = "both"; if (location.hash === "#script") script(); } jump(p.line - 1); };
function jump(i) { at = Math.max(0, i); if (location.hash !== "#script") { location.hash = "script"; return; } reveal(); }
let redraw = () => { }, changed = () => { }, bar = () => { }, marks = () => { }, reveal = () => { };
const play = i => run(async () => { if (unsaved()) await keep(); if (doc.saved) show({ story: doc.id, line: i + 1 }); })();

function choice() { return [h("div", { className: "row" }, choose(doc?.id, list.map(s => [s.id, `${s.title || s.id}`]), open), h("button", { onclick: create }, L("新增", "New")))]; }
function fileBar(...more) {
  const box = h("div", { className: "bar" });
  bar = () => box.replaceChildren(...[h("button", { className: "main", disabled: !doc || doc.saved, onclick: keep }, L("儲存", "Save")), h("button", { disabled: !doc, onclick: () => play(0) }, L("由頭播放", "Play")), h("button", { disabled: !doc?.past.length, title: "Ctrl+Z", onclick: () => back("past", "future") }, L("復原", "Undo")), h("button", { disabled: !doc?.future.length, onclick: () => back("future", "past") }, L("重做", "Redo")), ...more.map(f => f())].flat().filter(Boolean));
  bar(); return box;
}

// ---- the script, as cards, as text, or both
const labels = () => main().map(read).filter(o => o.type === "label").map(o => o.name);
const speakers = () => [...new Set(main().map(read).map(o => o.who).filter(Boolean))];
const scenesOf = () => { try { return JSON.parse(doc.json).scenes ?? {}; } catch { return {}; } };
const Commands = { scene: ["場景", "Scene"], title: ["標題卡", "Title card"], wait: ["等待", "Wait"], bus: ["巴士", "Bus"], look: ["轉頭", "Look"], seat: ["換座位", "Seat"], camera: ["鏡頭", "Camera"], fade: ["淡入淡出", "Fade"], weather: ["天氣", "Weather"], rain: ["雨量", "Rain"], preset: ["畫面風格", "Look of the picture"], riders: ["上層乘客", "Riders upstairs"], vanish: ["人物消失", "Vanish"], have: ["得到物品", "Have a thing"], lose: ["失去物品", "Lose a thing"], goto: ["跳到", "Go to"], if: ["如果", "If"], set: ["設定數值", "Set a counter"], add: ["加減數值", "Add to a counter"], end: ["完結", "The end"] };
const First = { scene: () => [Object.keys(scenesOf())[0] ?? ""], title: () => [L("標題", "Title")], wait: () => ["1"], bus: () => ["go"], look: () => ["0", "0", "1.5"], seat: () => ["U01A"], camera: () => ["seat"], fade: () => ["out", "2"], weather: () => ["light"], rain: () => ["0.5"], preset: () => ["auto"], riders: () => ["all"], vanish: () => [""], have: () => [words.things[0].id], lose: () => [words.things[0].id], goto: () => [labels()[0] ?? "end"], if: () => ["trust", ">=", "1", "->", labels()[0] ?? ""], set: () => ["trust", "1"], add: () => ["trust", "1"], end: () => [] };

/** The fields for the arguments of a direction. */
function argsOf(o, put) {
  const pick = (i, options, more) => { const have = options.some(x => (Array.isArray(x) ? x[0] : x) === o.args[i]); return choose(o.args[i], have ? options : [[o.args[i], o.args[i] ?? "?"], ...options], v => { o.args[i] = v; put(o); }, { "aria-label": o.name, ...more }); };
  const num = (i, hint) => h("input", { type: "number", step: "any", style: "width:84px", value: o.args[i] ?? "", placeholder: hint, title: hint, onchange: e => { o.args[i] = e.target.value; put(o); } });
  const word = (i, hint, wide) => h("input", { className: wide ? "grow" : "", style: wide ? "" : "width:100px", value: o.args[i] ?? "", placeholder: hint, title: hint, onchange: e => { o.args[i] = wide ? e.target.value : e.target.value.replace(/\s/g, ""); put(o); } });
  const all = (i, x) => choose(o.args.join(" "), x, v => { o.args = v.split(" ").filter(Boolean); put(o); });
  switch (o.name) {
    case "scene": return [pick(0, Object.keys(scenesOf()))];
    case "title": return [word(0, L("小字｜標題", "small line|title"), true)];
    case "goto": return [pick(0, labels())];
    case "if": return [word(0, L("數值", "counter")), pick(1, ["==", "!=", ">", "<", ">=", "<="]), num(2, ""), h("span", { style: "padding-top:3px" }, "→"), pick(4, labels())];
    case "set": case "add": return [word(0, L("數值", "counter")), num(1, "")];
    case "weather": return [pick(0, words.weather)]; case "riders": return [pick(0, [["all", L("全部", "all")], ["glass", L("只在玻璃上", "glass")], ["gone", L("沒有人", "gone")]])];
    case "seat": return [pick(0, words.seats)]; case "preset": return [pick(0, ["auto", ...words.looks])]; case "rain": return [num(0, L("0 至 1", "0 to 1"))];
    case "bus": return [pick(0, [["go", L("開走", "go")], ["hold", L("停住", "hold")]])];
    case "vanish": return [pick(0, [...new Set(Object.values(scenesOf()).flatMap(s => s.people ?? []).filter(p => p.loose).map(p => p.who))])];
    case "have": return [all(0, words.things.flatMap(t => t.pages.map(p => `${t.id} ${p}`.trim())))]; case "lose": return [pick(0, words.things.map(t => t.id))];
    case "look": return [num(0, L("向右幾度", "degrees right")), num(1, L("向上幾度", "degrees up")), num(2, L("秒", "seconds"))];
    case "fade": return [pick(0, [["in", L("淡入", "in")], ["out", L("淡出", "out")]]), num(1, L("秒", "seconds"))];
    case "camera": return [choose(o.args[0], [["seat", L("座位", "seat")], ["outside", L("車外", "outside")], ["street", L("街上", "street")]], v => { o.args = v === "street" ? ["street", "150", "-3", "1.6"] : [v]; put(o); }), ...(o.args[0] === "street" ? [num(1, L("沿路幾米", "metres along")), num(2, L("向右幾米", "metres right")), num(3, L("高度", "height"))] : [])];
    case "wait": { const k = ["stop", "at", "drive"].includes(o.args[0]) ? o.args[0] : "s", stops = Object.values(scenesOf()).flatMap(s => (s.route ?? words.fallback).stops.map(x => x.name)); return [choose(k, [["s", L("秒", "seconds")], ["drive", L("巴士開出", "until it drives")], ["stop", L("到站", "until a stop")], ["at", L("駛過（米）", "until metres")]], v => { o.args = { s: ["1"], drive: ["drive"], stop: ["stop", stops[1] ?? "1"], at: ["at", "200"] }[v]; put(o); }), ...(k === "s" ? [num(0, L("秒", "seconds"))] : k === "stop" ? [pick(1, [...new Set(stops)])] : k === "at" ? [num(1, L("米", "metres"))] : [])]; }
    case "end": return [];
    default: return [h("input", { className: "grow", value: o.args.join(" "), onchange: e => { o.args = e.target.value.split(/\s+/); put(o); } })];
  }
}

export async function script() {
  await ready(); redraw = script;
  const cards = h("div", { className: "cards" }), gutter = h("pre", { "aria-hidden": "true" }), area = h("textarea", { spellcheck: false, wrap: "off", "aria-label": textOf }), textBox = h("div", { className: "text" }, gutter, area), left = h("div", { className: "list" }), body = h("div", { className: "script" });
  if (!doc) { panes(choice(), h("div"), h("div")); return; }

  // -- text
  const fillText = () => { const l = doc.scripts[textOf]; if (area.value !== l.join("\n")) area.value = l.join("\n"); gutter.textContent = l.map((_, i) => i + 1).join("\n"); area.style.height = l.length * 20 + 40 + "px"; };
  let typing = false; const cardsSoon = later(() => { typing = false; if (mode === "both") fillCards(); outline(); }, 250);
  area.oninput = () => { if (!typing) { remember(); typing = true; } doc.scripts[textOf] = area.value.split("\n"); doc.saved = false; gutter.textContent = doc.scripts[textOf].map((_, i) => i + 1).join("\n"); area.style.height = doc.scripts[textOf].length * 20 + 40 + "px"; bar(); cardsSoon(); examineSoon(); };

  // -- cards
  let dragged = null;
  function fillCards() {
    const y = cards.scrollTop, others = Object.entries(Others).filter(([k, f]) => langs.has(k) && doc.scripts[f]), ok = Object.fromEntries(others.map(([k, f]) => [k, aligned(f)]));
    const names = h("datalist", { id: "speakers" }, speakers().map(n => h("option", { value: n })));
    cards.replaceChildren(names, ...others.filter(([k]) => !ok[k]).map(([k, f]) => h("p", { className: "bad" }, L(`${f} 和劇本的行數對不上，請先在文字模式改好。`, `${f} does not match the script line by line; put it right as text first.`))), adder(-1), ...main().map((raw, i) => card(raw, i, others.filter(([k]) => ok[k]))));
    cards.scrollTop = y; marks();
  }
  const area1 = (value, put, label, max) => h("textarea", { rows: 1, value, "aria-label": label, oninput: e => e.target.classList.toggle("bad", size(e.target.value) > max), className: size(value) > max ? "bad" : "", onchange: e => put(e.target.value), onkeydown: e => { if (e.key === "Enter" && !e.isComposing) { e.preventDefault(); e.target.blur(); } } });
  function card(raw, i, others) {
    const o = read(raw), put = x => { set(i, x); changed(["label", "command"].includes(x.type)); }, inner = [];
    if (o.type === "blank") return h("div", { className: "line", "data-i": i, style: "min-height:12px" }, h("button", { className: "no", tabIndex: -1 }, i + 1), h("div"), tools(i, o));
    if (o.type === "note") inner.push(h("input", { className: "grow dim", value: "# " + o.text, onchange: e => put({ ...o, text: e.target.value.replace(/^#\s*/, "") }) }));
    else if (o.type === "label") inner.push(h("input", { className: "grow", value: o.name, "aria-label": L("段落名稱", "Label"), onchange: e => put({ ...o, name: e.target.value }) }));
    else if (o.type === "choice") inner.push(h("span", { style: "padding-top:3px" }, "▸"), Object.assign(area1(o.text, v => put({ ...o, text: v }), L("選項", "Choice"), words.longestChoice), { style: "flex:1 1 50%" }), h("span", { style: "padding-top:3px" }, "→"), choose(o.to, [["", L("繼續", "go on")], ...labels(), ...(o.to && !labels().includes(o.to) ? [o.to] : [])], v => put({ ...o, to: v })));
    else if (o.type === "command") inner.push(choose(o.name, [...Object.entries(Commands).map(([k, w]) => [k, L(...w)]), ...(Commands[o.name] ? [] : [[o.name, "@" + o.name]])], v => put({ type: "command", name: v, args: First[v]() })), ...argsOf(o, put));
    else inner.push(h("input", { className: "who", list: "speakers", value: o.who, placeholder: L("旁白", "narration"), "aria-label": L("誰說", "Speaker"), onchange: e => put({ ...o, plain: false, who: e.target.value.trim() }) }), area1(o.text, v => put({ ...o, text: v }), L("台詞", "Line"), words.longestLine));
    if (["say", "choice"].includes(o.type) || o.name === "title") for (const [k, f] of others) {
      const p = partner(f, i), q = read(doc.scripts[f][p]), value = q.type === "command" ? q.args[0] : q.text;
      inner.push(h("div", { className: "tr" }, h("span", {}, k === "en" ? "EN" : "粵"), area1(value, v => { remember(); const j = partner(f, i); doc.scripts[f][j] = write(q.type === "command" ? { ...q, args: [v] } : { ...q, text: v }); changed(false); }, k, q.type === "choice" ? words.longestChoice : words.longestLine)));
    }
    return h("div", { className: "line " + o.type, "data-i": i }, handle(i), h("div", { className: "body" }, inner), tools(i, o));
  }
  const handle = i => h("button", { className: "no", draggable: true, title: L("拖動改變次序，或按 Alt+↑↓", "Drag to move, or Alt+Up and Down"), ondragstart: e => { dragged = i; e.dataTransfer.effectAllowed = "move"; }, ondragend: () => { dragged = null; cards.querySelectorAll(".over").forEach(x => x.classList.remove("over")); }, onkeydown: e => { const d = { ArrowUp: -1, ArrowDown: 1 }[e.key]; if (!d || !e.altKey || i + d < 0 || i + d >= main().length) return; e.preventDefault(); move(i, d > 0 ? i + 2 : i - 1); at = i + d; changed(true); cards.querySelector(`[data-i="${at}"] .no`)?.focus(); } }, i + 1);
  cards.ondragover = e => { if (dragged == null) return; e.preventDefault(); const t = e.target.closest(".line"); cards.querySelectorAll(".over").forEach(x => x.classList.remove("over")); t?.classList.add("over"); };
  cards.ondrop = e => { const t = e.target.closest(".line"); if (dragged == null || !t) return; e.preventDefault(); move(dragged, Number(t.dataset.i)); changed(true); };
  const tools = (i, o) => h("div", { className: "tools" }, o.type === "blank" ? null : h("button", { title: L("由這裏播放", "Play from here"), onclick: () => play(i) }, "▶"), adder(i), h("button", { title: L("刪除", "Delete"), onclick: () => { remove(i); changed(true); } }, "×"));
  function adder(i) {
    const make = { say: () => L("新台詞", "New line"), who: () => (speakers()[0] ?? L("司機", "Driver")) + "：……", choice: () => "* " + L("選項", "choice"), label: () => { let n = labels().length + 1; while (labels().includes("part" + n)) n++; return `== part${n} ==`; }, note: () => "# ", blank: () => "" };
    const options = [["", "+"], ["say", L("旁白", "Narration")], ["who", L("對白", "Somebody speaks")], ["choice", L("選項", "Choice")], ["label", L("段落", "Label")], ...Object.entries(Commands).map(([k, w]) => ["@" + k, "@ " + L(...w)]), ["note", L("備註", "Note")], ["blank", L("空行", "Empty line")]];
    return choose("", options, v => { if (!v) return; insert(i, v[0] === "@" ? write({ type: "command", name: v.slice(1), args: First[v.slice(1)]() }) : make[v]()); at = i + 1; changed(true); const c = cards.querySelector(`[data-i="${at}"] textarea, [data-i="${at}"] input`); c?.focus(); c?.select?.(); }, { title: L("在下面加入", "Add below"), "aria-label": L("在下面加入", "Add below"), style: "width:44px" });
  }

  // -- both
  const outline = () => left.replaceChildren(...main().map((l, i) => [read(l), i]).filter(([o]) => o.type === "label" || o.type === "command" && o.name === "scene").map(([o, i]) => h("button", { onclick: () => jump(i) }, h("span", { className: "n" }, i + 1), h("span", { className: "grow" }, o.type === "label" ? o.name : L("場景 ", "Scene ") + o.args[0]))));
  changed = (whole = true) => { if (mode !== "text") { if (whole) fillCards(); else marks(); } if (mode !== "cards") fillText(); outline(); bar(); examineSoon(); };
  marks = () => { const bad = new Set(wrong.filter(p => (p.file ?? Main) === Main && p.line).map(p => p.line - 1)); cards.querySelectorAll(".line").forEach(c => { c.classList.toggle("wrong", bad.has(Number(c.dataset.i))); c.classList.toggle("at", Number(c.dataset.i) === at); }); };
  reveal = () => { marks(); cards.querySelector(`[data-i="${at}"]`)?.scrollIntoView({ block: "center" }); if (mode !== "cards") { textBox.scrollTop = at * 20 - 120; const l = doc.scripts[textOf].slice(0, at); const from = l.join("\n").length + (at ? 1 : 0); area.focus({ preventScroll: true }); area.setSelectionRange(from, from + (doc.scripts[textOf][at]?.length ?? 0)); } };
  const arrange = () => { localStorage.mode = mode; body.replaceChildren(...(mode === "cards" ? [cards] : mode === "text" ? [textBox] : [textBox, cards])); if (mode !== "cards") fillText(); if (mode !== "text") fillCards(); };
  const modes = () => choose(mode, [["cards", L("卡片", "Cards")], ["text", L("文字", "Text")], ["both", L("並排", "Both")]], v => { mode = v; arrange(); bar(); reveal(); }, { "aria-label": L("模式", "Mode") });
  const tongue = () => mode === "cards" ? null : choose(textOf, Object.keys(doc.scripts), v => { textOf = v; fillText(); }, { "aria-label": L("檔案", "File") });
  const beside = () => mode === "text" ? null : Object.entries(Others).map(([k, f]) => doc.scripts[f] ? h("label", { className: "row", style: "margin:0" }, h("input", { type: "checkbox", checked: langs.has(k), onchange: e => { e.target.checked ? langs.add(k) : langs.delete(k); localStorage.langs = [...langs].join(","); fillCards(); } }), k === "en" ? "English" : "粵語") : h("button", { onclick: () => { remember(); doc.scripts[f] = [...main()]; langs.add(k); changed(); script(); } }, k === "en" ? L("加入英文", "Add English") : L("加入粵語", "Add Cantonese")));
  panes([choice(), h("h3", {}, L("段落", "Parts")), left], [fileBar(modes, tongue, beside), body], [
    h("h3", {}, L("說明", "How it works")), h("p", {}, L("每張卡片就是 script.txt 的一行，兩種模式改的是同一份文字。", "Each card is one line of script.txt; both modes change the same text.")), h("p", {}, L("卡片右邊的 + 在下面加入，▶ 由那一行開始播放（會先儲存）。", "On the right of a card, + adds one below and ▶ plays from that line (it saves first).")), h("p", {}, L("行號可以拖動。英文和粵語稿會跟着一起移動和刪除。", "Drag a line by its number. The English and Cantonese scripts move and delete with it.")),
    h("p", { className: "dim" }, L("加入新譯稿時會先抄一份中文；英文稿還要在「場景」頁填上英文標題。全部寫法見 docs/stories.md。", "A new translation starts as a copy of the Chinese; for English also fill in the English title under Scenes. docs/stories.md has the whole syntax."))]);
  arrange(); outline(); if (at) reveal(); await examine();
}
addEventListener("keydown", e => { if (!doc || location.hash !== "#script" || !(e.ctrlKey || e.metaKey) || e.key.toLowerCase() !== "z" || /TEXTAREA|INPUT/.test(document.activeElement.tagName)) return; e.preventDefault(); e.shiftKey ? back("future", "past") : back("past", "future"); });

// ---- how the parts hang together
export function parts(lines) {
  const out = [], start = (name, i, kind) => out.push({ name, i, kind, first: "", to: [], open: true });
  const last = () => out.at(-1);
  lines.forEach((raw, i) => {
    const o = read(raw), n = last(), pending = n?.choosing && o.type !== "choice" && !["blank", "note"].includes(o.type);
    // Every option leads elsewhere: nobody gets past them.
    if (pending) { if (n.choosing.every(c => c.to)) n.open = false; n.choosing = null; }
    if (o.type === "label" || o.type === "command" && o.name === "scene") { if (n?.open) n.to.push({ next: true }); start(o.type === "label" ? o.name : o.args[0] ?? "?", i, o.type); return; }
    if (!n || !n.open) return;
    if (o.type === "choice") { (n.choosing ??= []).push(o); if (o.to) n.to.push({ label: o.to, words: o.text }); }
    else if (o.type === "command" && o.name === "goto") { n.to.push({ label: o.args[0] }); n.open = false; }
    else if (o.type === "command" && o.name === "if") n.to.push({ label: o.args.at(-1), words: o.args.slice(0, 3).join(" "), maybe: true });
    else if (o.type === "command" && o.name === "end") { n.end = true; n.open = false; }
    else if (o.type === "say" && !n.first) n.first = (o.who ? o.who + "：" : "") + o.text;
  });
  if (last()?.choosing?.every(c => c.to)) last().open = false;
  out.forEach((n, k) => { n.to = n.to.map(t => ({ ...t, node: t.next ? out[k + 1] : out.find(x => x.kind === "label" && x.name === t.label) })).filter(t => t.node); });
  const todo = out.length ? [out[0]] : []; if (out[0]) out[0].depth = 0;
  while (todo.length) { const n = todo.shift(); for (const t of n.to) if (t.node.depth == null) { t.node.depth = n.depth + 1; todo.push(t.node); } }
  return out;
}
export async function branches() {
  await ready(); redraw = branches; changed = branches; marks = () => { }; const left = h("div", { className: "list" }), graph = h("div", { className: "graph" });
  if (!doc) { panes(choice(), h("div"), h("div")); return; }
  const nodes = parts(main()), W = 190, H = 58, deepest = Math.max(0, ...nodes.map(n => n.depth ?? 0)), columns = {}; let rows = 0;
  for (const n of nodes) { const d = n.depth ?? deepest + 1; n.x = 20 + d * (W + 90); const r = columns[d] = (columns[d] ?? -1) + 1; n.y = 20 + r * (H + 34); rows = Math.max(rows, r); }
  const cut = (t, n) => { let s = "", w = 0; for (const c of t) { w += size(c); if (w > n) return s + "…"; s += c; } return s; };
  const s = svg("svg", { width: 40 + (deepest + 2) * (W + 90), height: 60 + (rows + 1) * (H + 34) });
  for (const n of nodes) n.to.forEach((t, k) => { const m = t.node, beside = m.x === n.x, back = m.x < n.x, x1 = back ? n.x + W / 2 : n.x + W, y1 = back ? n.y + H : n.y + 12 + (k + .5) * (H - 24) / n.to.length, x2 = back ? m.x + W / 2 + 12 : m.x, y2 = back ? m.y + H : m.y + H / 2, b = beside ? `M${n.x + W} ${y1} C${n.x + W + 40} ${y1} ${m.x + W + 40} ${m.y + H / 2} ${m.x + W} ${m.y + H / 2}` : back ? `M${x1} ${y1} C${x1} ${y1 + 40} ${x2} ${y2 + 40} ${x2} ${y2}` : `M${x1} ${y1} C${x1 + 45} ${y1} ${x2 - 45} ${y2} ${x2} ${y2}`; s.append(svg("path", { d: b, fill: "none", stroke: "#8a8a90", "stroke-width": 1.3, "stroke-dasharray": t.maybe ? "4 3" : null })); if (t.words) s.append(svg("text", { x: back ? x1 + 4 : x1 + 6, y: back ? y1 + 14 : y1 - 3, opacity: .8 }, cut(t.words, 6.5))); });
  for (const n of nodes) s.append(svg("g", { class: "node", tabindex: 0, role: "button", onclick: () => jump(n.i), onkeydown: e => { if (e.key === "Enter") jump(n.i); } }, svg("title", {}, `${n.name}\n${n.first}`), svg("rect", { x: n.x, y: n.y, width: W, height: H, rx: 4, fill: "var(--side)", stroke: n.depth == null ? "var(--bad)" : n.kind === "scene" ? "var(--on)" : "var(--line)", "stroke-width": n.depth == null || n.kind === "scene" ? 2 : 1 }), svg("text", { x: n.x + 8, y: n.y + 19, "font-weight": 600 }, cut((n.kind === "scene" ? L("場景 ", "Scene ") : "") + n.name + (n.end ? L("（完結）", " (end)") : ""), 13)), svg("text", { x: n.x + 8, y: n.y + 40, opacity: .7 }, cut(n.first, 14))));
  graph.append(s); const lost = nodes.filter(n => n.depth == null);
  left.append(...nodes.map(n => h("button", { onclick: () => jump(n.i) }, h("span", { className: "n" }, n.i + 1), h("span", { className: "grow" + (n.depth == null ? " bad" : "") }, n.name))));
  panes([choice(), h("h3", {}, L("段落", "Parts")), left], [fileBar(), graph], [h("h3", {}, L("圖例", "Legend")), h("p", {}, L("藍框：場景開始。紅框：沒有路可以走到。虛線：視乎條件。", "Blue: a scene begins. Red: nothing leads there. Broken line: depends on a counter.")), h("p", {}, L("按一下段落，到劇本的那一行。", "Click a part to go to its line in the script.")), h("p", { className: lost.length ? "bad" : "dim" }, L(`共 ${nodes.length} 段，${lost.length} 段走不到。`, `${nodes.length} parts, ${lost.length} out of reach.`))]);
  await examine();
}

// ---- scenes: where, when, who
/** Short lists and objects stay on one line, as somebody would write them. */
export function print(v, pad = "") {
  const flat = JSON.stringify(v, null, 1)?.replace(/\n\s*/g, " ") ?? "null";
  if (v === null || typeof v !== "object" || pad.length + flat.length < 110 && pad.length > 0 && !Object.values(v).some(x => x && typeof x === "object" && Object.keys(x).length > 3)) return flat;
  const inner = pad + "  ", items = Array.isArray(v) ? v.map(x => inner + print(x, inner)) : Object.entries(v).filter(([, x]) => x !== undefined).map(([k, x]) => `${inner}${JSON.stringify(k)}: ${print(x, inner)}`);
  return items.length ? (Array.isArray(v) ? "[" : "{") + "\n" + items.join(",\n") + "\n" + pad + (Array.isArray(v) ? "]" : "}") : Array.isArray(v) ? "[]" : "{}";
}
let scene = null, person = null;
export async function scenes() {
  await ready(); redraw = scenes; marks = () => { };
  if (!doc) { panes(choice(), h("div"), h("div")); return; }
  let story; try { story = JSON.parse(doc.json); } catch (e) {
    const area = h("textarea", { style: "flex:1;font-family:monospace;border:0;resize:none", value: doc.json, oninput: e => { doc.json = e.target.value; doc.saved = false; bar(); examineSoon(); } });
    panes(choice(), [fileBar(), area], h("p", {}, L("story.json 有註解或格式錯誤，只能當文字修改：", "story.json has comments or a mistake, so it can only be changed as text: ") + e.message)); await examine(); return;
  }
  const all = story.scenes ??= {}; if (!all[scene]) scene = Object.keys(all)[0] ?? null; const it = all[scene];
  const saved = (await api("routes")).filter(r => r.route), props = h("div"), top = h("div");
  const map = new StreetMap({ pick: p => { if (p.kind === "person") { person = p.i; form(); people(); } else map.go(p.s); }, ground: (s, x) => { if (it?.people?.[person]) { Object.assign(it.people[person], { at: Math.round(s * 10) / 10, x: Math.round(x * 100) / 100 }); touched(); } } });
  const store = () => { doc.json = print(story) + "\n"; doc.saved = false; bar(); examineSoon(); };
  const touched = (street = false) => { store(); if (street) build(); else people(); form(); };
  const put = (o, k, again) => v => { if (v === null || v === "" || v === false) delete o[k]; else o[k] = v; touched(again); };
  let plan = null;
  const build = run(async () => { if (!it) return; const d = await api("route", { name: "", seed: it.seed ?? 1234, route: it.route ?? words.fallback }); if (d.path) { plan = shown(d); plan.places = plan.places.filter(p => !["convenience", "ramen", "izakaya", "bakery", "stairs"].includes(p.kind)); map.set(plan); people(); } });
  function people() { if (!plan) return; map.extra = (it.people ?? []).map((p, i) => { const [x, z] = map.at(p.at, p.x); return { kind: "person", i, s: p.at, x, z, words: p.who, colour: p.loose ? "#a3c" : "#07a", on: i === person }; }); map.current = it.at ?? null; map.draw(); }
  function form() {
    if (!it) { props.replaceChildren(); return; } const who = it.people?.[person], out = [h("h3", {}, L(`場景 ${scene}`, `Scene ${scene}`))];
    out.push(h("div", { className: "row" }, choose("", [["", L("套用已儲存的線路……", "Take a saved route...")], ...saved.map((r, i) => [i, r.name || r.id]), ["n28", L("固定路線 N28", "The fixed route N28")]], v => { if (v === "") return; if (v === "n28") delete it.route; else { it.route = JSON.parse(JSON.stringify(saved[v].route)); it.seed = saved[v].seed; } touched(true); })));
    out.push(field(L("種子", "Seed"), number(it.seed ?? 1234, put(it, "seed", true), { min: 0 })), field(L("起點（米）", "Start at (metres)"), number(it.at, put(it, "at"), { placeholder: L("總站", "terminus") })), field(L("座位", "Seat"), choose(it.seat ?? "U01A", words.seats, put(it, "seat"))), field(L("天氣", "Weather"), choose((it.weather ?? "auto").toLowerCase(), words.weather, put(it, "weather"))), field(L("固定雨量", "Hold the rain at"), number(it.rain, put(it, "rain"), { min: 0, max: 1, step: .1, placeholder: L("不固定", "not held") })), field(L("畫面風格", "Look"), choose(it.preset ?? "", [["", L("自動", "automatic")], ...words.looks], put(it, "preset"))), field(L("可自由走動", "Player may roam"), check(it.roam, put(it, "roam"))));
    out.push(h("h3", {}, L("街上的人", "People in the street")), h("div", { className: "list" }, (it.people ?? []).map((p, i) => h("button", { "aria-current": String(i === person), onclick: () => { person = i; map.go(p.at); people(); form(); } }, h("span", { className: "n" }, Math.round(p.at)), h("span", { className: "grow" }, p.who)))), h("div", { className: "row", style: "margin-top:6px" }, h("button", { onclick: () => { (it.people ??= []).push({ who: words.cast[0], at: Math.round(map.current ?? 150), x: -3 }); person = it.people.length - 1; touched(); } }, L("加入人物", "Add somebody"))));
    if (who) out.push(h("p", { className: "dim" }, L("按地圖把這個人放到那裏。", "Click the map to put them there.")), field(L("人物", "Who"), choose(who.who, words.cast, put(who, "who"))), field(L("沿路（米）", "Along (metres)"), number(who.at, v => { who.at = v ?? 0; touched(); }, { step: .1 })), field(L("向右（米）", "Right (metres)"), number(who.x, v => { who.x = v ?? 0; touched(); }, { step: .1 })), field(L("轉向（度）", "Turned (degrees)"), number(who.turn ?? 0, put(who, "turn"))), field(L("撐傘", "Umbrella"), check(who.umbrella, put(who, "umbrella"))), field(L("可以消失", "Can vanish"), check(who.loose, put(who, "loose"))), h("div", { className: "row" }, h("button", { onclick: () => show({ seed: it.seed ?? 1234, route: it.route, eye: [who.at, 0, 1.6], yaw: who.x < 0 ? -90 : 90 }) }, L("看看這個位置", "See the place")), h("button", { onclick: () => { it.people.splice(person, 1); person = null; touched(); } }, L("移除", "Remove"))));
    out.push(h("p", {}, h("button", { onclick: () => show({ seed: it.seed ?? 1234, route: it.route, at: it.at ?? null }) }, L("在遊戲看這個場景的街道", "See this scene's street in the game"))));
    props.replaceChildren(...out);
  }
  const eng = story.english ?? {}, engPut = k => v => { story.english = { ...eng, [k]: v }; if (!story.english.title && !story.english.about) delete story.english; touched(); scenes(); };
  top.append(h("h3", {}, L("故事", "Story")), field(L("標題", "Title"), text(story.title, v => { story.title = v; store(); })), field(L("簡介", "About"), text(story.about, v => { story.about = v; store(); })), field(L("英文標題", "English title"), text(eng.title, engPut("title"))), field(L("英文簡介", "English about"), text(eng.about, engPut("about"))), field(L("作者", "Author"), text(story.author, v => { story.author = v; store(); })), field(L("巴士顏色", "Bus"), choose(story.livery ?? "green", words.liveries, v => { story.livery = v; store(); })));
  const add = run(async () => { const a = await ask(L("新場景", "New scene"), [{ name: L("名稱", "Name"), id: true }]); if (!a || all[a[0]]) return; all[a[0]] = { seed: 28, seat: "U01A", weather: "light" }; scene = a[0]; person = null; store(); scenes(); });
  changed = () => { bar(); }; panes([choice(), h("h3", {}, L("場景", "Scenes")), h("div", { className: "list" }, Object.keys(all).map(k => h("button", { "aria-current": String(k === scene), onclick: () => { scene = k; person = null; scenes(); } }, h("span", { className: "grow" }, k)))), h("div", { className: "row", style: "margin-top:6px" }, h("button", { onclick: add }, L("新增場景", "New scene"))), top], [fileBar(), map.canvas], props);
  form(); await build(); await examine();
}
