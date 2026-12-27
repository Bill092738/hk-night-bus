import { h, L, english, setEnglish, api, run, watch, failed } from "./base.js";
import * as game from "./game.js";
import * as story from "./story.js";

const Pages = [
  [() => L("遊戲", "Game"), [["seeds", () => L("種子", "Seeds"), game.seeds], ["routes", () => L("線路", "Routes"), game.routes], ["assets", () => L("素材", "Assets"), game.assets], ["street", () => L("結構", "Structure"), game.structure]]],
  [() => L("故事", "Stories"), [["script", () => L("劇本", "Script"), story.script], ["branches", () => L("分支", "Branches"), story.branches], ["scenes", () => L("場景", "Scenes"), story.scenes]]],
];
const all = Pages.flatMap(g => g[1]);

function head(page) {
  document.querySelector("header").replaceChildren(...Pages.flatMap(([name, tabs]) => [h("b", {}, name()), ...tabs.map(([id, t]) => h("button", { className: "tab", role: "tab", "aria-selected": String(id === page), onclick: () => location.hash = id }, t()))]),
    h("span", { className: "gap" }),
    h("button", { id: "stop", hidden: true, onclick: run(async () => { await api("preview/stop", {}); watch(); }) }, L("關閉遊戲視窗", "Close the game window")),
    h("button", { lang: english ? "zh-Hant" : "en", onclick: () => { setEnglish(!english); open(); } }, english ? "中文" : "English"));
}

async function open() {
  const [id, , page] = all.find(p => p[0] === location.hash.slice(1)) ?? all[0];
  head(id); watch();
  try { await page(); } catch (e) { failed(e); }
}
setEnglish(english);
addEventListener("hashchange", open);
addEventListener("beforeunload", e => { if (story.unsaved() || game.unsaved()) e.preventDefault(); });
addEventListener("keydown", e => { if ((e.ctrlKey || e.metaKey) && e.key === "s") { e.preventDefault(); location.hash === "#routes" ? game.keep() : ["#script", "#branches", "#scenes"].includes(location.hash) && story.keep(); } });
open();
