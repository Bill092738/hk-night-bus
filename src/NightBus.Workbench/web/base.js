// Words, elements and requests, for all pages of the workbench.
export let english = (localStorage.lang ?? (navigator.language.startsWith("zh") ? "zh" : "en")) === "en";
export function setEnglish(on) { english = on; localStorage.lang = on ? "en" : "zh"; document.documentElement.lang = on ? "en" : "zh-Hant"; }
/** Both languages at once, as in the game. */
export const L = (zh, en) => english ? en : zh;

/** h("button", {onclick, title}, "text", node, ...). Text is only ever text. */
export function h(tag, props = {}, ...children) {
  const e = document.createElement(tag);
  for (const [k, v] of Object.entries(props ?? {})) {
    if (v == null || v === false) continue;
    if (k in e && !k.startsWith("aria-") && k !== "list") e[k] = v; else e.setAttribute(k, v);
  }
  e.append(...children.flat(9).filter(c => c != null && c !== false));
  return e;
}
export function svg(tag, props = {}, ...children) {
  const e = document.createElementNS("http://www.w3.org/2000/svg", tag);
  for (const [k, v] of Object.entries(props)) if (v != null) typeof v === "function" ? e[k] = v : e.setAttribute(k, v);
  e.append(...children.flat(9).filter(c => c != null));
  return e;
}

export async function api(path, body, method = body === undefined ? "GET" : "POST") {
  const r = await fetch("/api/" + path, { method, headers: { "X-Workbench": "1" }, body: body === undefined ? undefined : JSON.stringify(body) });
  const d = await r.json().catch(() => null);
  if (!r.ok) { const e = new Error(d?.error ? L(d.error.zh, d.error.en) : `${r.status}`); e.status = r.status; throw e; }
  return d;
}

export const main = document.querySelector("main"), footer = document.querySelector("footer");
export function panes(left, mid, right) {
  const s = (c, x) => h("section", { className: c }, x);
  main.replaceChildren(s("left", left), s("mid", mid), s("right", right));
}

/** One line at the bottom, or a list of what is wrong; a click goes there. */
export function say(text, kind = "") { footer.replaceChildren(h("div", { className: kind }, text)); }
export function issues(list, go, fine = L("沒有問題", "Nothing wrong"), extra = []) {
  const rows = list.slice(0, 200).map(p => h("button", { className: "issue", onclick: () => go(p) },
    h("span", { className: "where" }, p.line != null ? `${p.file ?? ""}:${p.line}` : p.s != null ? `${p.s} m` : p.file ?? ""), h("span", { className: p.soft ? "warn" : "bad" }, L(p.zh, p.en))));
  footer.replaceChildren(h("div", { className: list.length ? "" : "dim" }, list.length ? L(`${list.length} 個問題`, `${list.length} to look at`) : fine, ...extra), ...rows);
}
export const failed = e => { console.error(e); say(e.message, "bad"); };
/** For handlers: whatever goes wrong is said at the bottom. */
export const run = f => async (...a) => { try { return await f(...a); } catch (e) { failed(e); } };
export function later(f, ms = 300) { let t; return (...a) => { clearTimeout(t); t = setTimeout(() => f(...a), ms); }; }

export const field = (name, input) => h("label", { className: "field" }, h("span", {}, name), input);
export function number(value, set, more = {}) { return h("input", { type: "number", value: value ?? "", ...more, onchange: e => { const v = e.target.value === "" ? null : Number(e.target.value); if (v == null || Number.isFinite(v)) set(v); } }); }
export function text(value, set, more = {}) { return h("input", { type: "text", value: value ?? "", ...more, onchange: e => set(e.target.value) }); }
export function check(value, set) { return h("input", { type: "checkbox", checked: !!value, onchange: e => set(e.target.checked) }); }
/** options: [value, words] or plain strings. */
export function choose(value, options, set, more = {}) {
  const all = options.map(o => Array.isArray(o) ? o : [o, o]);
  const s = h("select", { ...more, onchange: e => set(all[e.target.selectedIndex][0]) }, all.map(([, w]) => h("option", {}, w)));
  s.selectedIndex = all.findIndex(([v]) => v === value);
  return s;
}

/** Asks for a name: small letters, digits and hyphens. */
export function ask(title, fields) {
  return new Promise(done => {
    const inputs = fields.map(f => h("input", { value: f.value ?? "", pattern: f.id ? "[a-z0-9][a-z0-9\\-]{0,39}" : null, required: true, title: f.id ? L("小寫英文字母、數字和連字號", "small letters, digits and hyphens") : "" }));
    const d = h("dialog", { onclose: () => { d.remove(); done(d.returnValue === "ok" ? inputs.map(i => i.value.trim()) : null); } },
      h("form", { method: "dialog" }, h("h3", {}, title), fields.map((f, i) => field(f.name, inputs[i])),
        h("div", { className: "row" }, h("button", { className: "main", value: "ok" }, L("確定", "OK")), h("button", { value: "", formNoValidate: true }, L("取消", "Cancel")))));
    document.body.append(d); d.showModal();
  });
}

export const show = run(async order => {
  say(L("遊戲視窗正在打開。第一次要先編譯，需時較長……", "Opening the game window. The first time it is compiled, which takes a while..."));
  await api("preview", { ...order, english });
  watch();
});
let watching;
/** What the window says, as long as it is open. */
export function watch() {
  clearTimeout(watching);
  const step = async () => {
    const s = await api("preview").catch(() => null), b = document.querySelector("#stop");
    if (b) b.hidden = !s?.running;
    if (s && !s.running && s.said.length) { const wrong = s.said.filter(l => /error|exception|no |line /i.test(l)); if (wrong.length) say(L("遊戲視窗：", "Game window: ") + wrong.slice(-3).join("  "), "warn"); }
    if (s?.running) watching = setTimeout(step, 2500);
  };
  step();
}
