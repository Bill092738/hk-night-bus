// The page's behaviour: Carbon's web components, the language switch, a
// download button for the visitor's system, the ride in the hero and "Try a
// street". Everything else is static HTML.
import "@fontsource/ibm-plex-sans/latin-300.css";
import "@fontsource/ibm-plex-sans/latin-400.css";
import "@fontsource/ibm-plex-sans/latin-600.css";
import "./styles.scss";

// Each import registers one element (cds-button, ...). Importing the
// components' index.js would pull in every variant and triple the size.
import "@carbon/web-components/es/components/button/button.js";
import "@carbon/web-components/es/components/link/link.js";
import "@carbon/web-components/es/components/skip-to-content/skip-to-content.js";
import "@carbon/web-components/es/components/tag/tag.js";
import "@carbon/web-components/es/components/tile/tile.js";
import "@carbon/web-components/es/components/ui-shell/header.js";
import "@carbon/web-components/es/components/ui-shell/header-name.js";
import "@carbon/web-components/es/components/ui-shell/header-nav.js";
import "@carbon/web-components/es/components/ui-shell/header-nav-item.js";

import { chinese, said, type Language } from "./strings.ts";
import type { Facts } from "./street/panel.ts";

const get = <T extends HTMLElement>(id: string) => document.getElementById(id) as T;
const query = new URLSearchParams(location.search);
const calm = matchMedia("(prefers-reduced-motion: reduce)").matches;

// --- language -----------------------------------------------------------------

const storageKey = "hk-night-bus-language";
const original = new Map<Element, string>();
const englishTitle = document.title;
let language: Language = "en";
let facts: Facts | undefined;
let note: "loading" | "building" | "failed" | "drag" | "" = "";
let paused = false;

/** English for everything but Chinese. */
const match = (tag: string): Language => (/^(zh|yue)/i.test(tag) ? "zh-HK" : "en");

function store(value?: string): string | null {
  try {
    if (value) {
      localStorage.setItem(storageKey, value);
    }
    return localStorage.getItem(storageKey);
  } catch {
    return null;     // storage switched off
  }
}

function applyLanguage(to: Language): void {
  language = to;
  document.documentElement.lang = to;
  document.title = to === "en" ? englishTitle : chinese["page.title"];
  for (const e of document.querySelectorAll<HTMLElement>("[data-i18n]")) {
    if (!original.has(e)) {
      original.set(e, e.textContent!.trim());
    }
    e.textContent = to === "en" ? original.get(e)! : (chinese[e.dataset.i18n!] ?? original.get(e)!);
  }
  for (const e of document.querySelectorAll<HTMLElement>("[data-i18n-label]")) {
    if (!original.has(e)) {
      original.set(e, e.getAttribute("aria-label")!);
    }
    e.setAttribute("aria-label", to === "en" ? original.get(e)! : (chinese[e.dataset.i18nLabel!] ?? original.get(e)!));
  }
  showDownload();
  showFacts();
  showNote();
  showPause();
}

if (import.meta.env.DEV) {
  const keys = [...document.querySelectorAll<HTMLElement>("[data-i18n], [data-i18n-label]")].map((e) => e.dataset.i18n ?? e.dataset.i18nLabel!);
  const missing = keys.filter((k) => !(k in chinese));
  const unused = Object.keys(chinese).filter((k) => k !== "page.title" && !keys.includes(k));
  if (missing.length + unused.length > 0) {
    console.warn("strings.ts lacks", missing, "and has too much:", unused);
  }
}

// --- download -------------------------------------------------------------------

function system(): "linux" | "windows" | "mac" | null {
  const agent = navigator.userAgent;
  if (/Android|iPhone|iPad/i.test(agent) || (/Mac/i.test(agent) && navigator.maxTouchPoints > 1)) {
    return null;
  }
  return /Windows/i.test(agent) ? "windows" : /Mac OS X/i.test(agent) ? "mac" : /Linux|X11|CrOS/i.test(agent) ? "linux" : null;
}

// The big button downloads the package for this system straight away. Which
// of its two a Mac needs a browser can't tell, so there it leads to both.
function showDownload(): void {
  const button = get<HTMLElement & { href: string }>("download-primary");
  const mine = system();
  if (!mine) {
    return;
  }
  const tile = document.querySelector(`[data-platform="${mine}"]`)!;
  tile.classList.add("platform--yours");
  if (mine !== "mac") {
    button.href = tile.querySelector("cds-button")!.getAttribute("href")!;
  }
  button.querySelector("span")!.textContent = said[language][mine];
}

// --- the ride in the hero --------------------------------------------------------

const film = get<HTMLVideoElement>("ride");
if (calm) {
  film.controls = true;
} else {
  new IntersectionObserver(([e]) => {
    if (e.isIntersecting) {
      film.play().catch(() => (film.controls = true));
    } else {
      film.pause();
    }
  }, { threshold: 0.2 }).observe(film);
}

// --- try a street ------------------------------------------------------------------

const seed = get<HTMLInputElement>("seed");
const canvas = get<HTMLCanvasElement>("view");
const stage = get("stage");
const names = get("stop-names");
let asked = 0;

function showNote(): void {
  get("stage-note").textContent = note ? said[language][note] : "";
}
function showPause(): void {
  const b = get("pause");
  b.setAttribute("aria-pressed", String(paused));
  b.textContent = paused ? said[language].resume : language === "en" ? "Pause" : chinese["street.pause"];
}

function showFacts(): void {
  if (!facts) {
    return;
  }
  const t = said[language];
  const name = (s: Facts["stops"][number]) => (language === "en" ? s.english : s.name);
  const put = (id: string, text: string) => (get(id).textContent = text);
  put("fact-number", facts.number);
  put("fact-destination", language === "en" ? facts.stops.at(-1)!.english : facts.destination);
  put("command", `NightBus --seed ${facts.seed}`);
  put("fact-length", t.metres(facts.length));
  for (const k of ["houses", "signs", "shops"] as const) {
    put(`fact-${k}`, facts[k].toLocaleString("en"));
  }
  put("fact-stops", facts.stops.map(name).join(" · "));
  put("fact-events", facts.events.map((e) => t.events[e.kind]).join(" · ") || t.quiet);
  names.replaceChildren(...facts.stops.map((s) => {
    const e = document.createElement("span");
    e.textContent = name(s);
    return e;
  }));
  get("facts").hidden = false;
  canvas.setAttribute("aria-label", `${facts.number} · ${facts.stops.map(name).join(", ")}`);
}

function placeNames(places: { x: number; y: number }[]): void {
  names.hidden = places.length === 0;
  places.forEach((p, i) => {
    const e = names.children[i] as HTMLElement | undefined;
    if (e) {
      e.style.left = `${p.x * 100}%`;
      e.style.top = `${p.y * 100}%`;
      e.classList.toggle("left", p.x > 0.72);
    }
  });
}

/** Whether a newer page has been put online since this one was loaded; its files are gone then. Asks past the cache, and renews it. */
async function outdated(): Promise<boolean> {
  const mine = document.querySelector<HTMLScriptElement>('script[type="module"][src]')?.src.split("/").pop();
  const now = await fetch(location.href.split("#")[0], { cache: "reload" }).then((r) => (r.ok ? r.text() : ""), () => "");
  return !!mine && now.includes("</html>") && !now.includes(mine);
}

async function build(): Promise<void> {
  const mine = ++asked;
  const n = Math.min(2147483647, Math.max(1, Number(seed.value.replace(/\D/g, "")) || 1));
  seed.value = String(n);
  stage.dataset.state = "busy";
  note = facts ? "building" : "loading";
  showNote();
  try {
    const panel = await import("./street/panel.ts");
    const made = await panel.ride(canvas, n, placeNames);
    if (mine !== asked) {
      return;
    }
    const first = !facts;
    facts = made;
    stage.dataset.state = "ready";
    note = first ? "drag" : "";
    showFacts();
    showNote();
    setTimeout(() => {
      if (note === "drag") {
        note = "";
        showNote();
      }
    }, 5000);
    if (calm && first) {
      paused = true;
      panel.setPaused(true);
      showPause();
    }
    if (query.has("s")) {
      panel.goTo(Number(query.get("s")));
    }
    if (query.get("view") === "plan") {
      document.querySelector<HTMLElement>('[data-mode="plan"]')!.click();
    }
  } catch (error) {
    console.error(error);
    if (sessionStorage.getItem("reloaded") !== location.href && (await outdated())) {
      sessionStorage.setItem("reloaded", location.href);     // once, whatever happens
      location.reload();
      return;
    }
    stage.dataset.state = "failed";
    note = "failed";
    showNote();
  }
}

get("street-form").addEventListener("submit", (e) => {
  e.preventDefault();
  void build();
});
get("another").addEventListener("click", () => {
  seed.value = String(1 + Math.floor(Math.random() * 99999));
  void build();
});
seed.addEventListener("input", () => (seed.value = seed.value.replace(/\D/g, "")));
for (const b of document.querySelectorAll<HTMLButtonElement>("[data-mode]")) {
  b.addEventListener("click", async () => {
    document.querySelectorAll("[data-mode]").forEach((x) => x.setAttribute("aria-pressed", String(x === b)));
    (await import("./street/panel.ts")).setMode(b.dataset.mode as "ride" | "plan");
  });
}
get("pause").addEventListener("click", async () => {
  paused = !paused;
  showPause();
  (await import("./street/panel.ts")).setPaused(paused);
});

// Two megabytes that not everybody needs: fetched when the section comes near.
if (query.has("seed")) {
  seed.value = query.get("seed")!;
}
const near = new IntersectionObserver(([e]) => {
  if (e.isIntersecting) {
    near.disconnect();
    void build();
  }
}, { rootMargin: "300px" });
near.observe(stage);

// --- start ---------------------------------------------------------------------------

const list = get<HTMLSelectElement>("language");
applyLanguage(match(query.get("lang") ?? store() ?? navigator.language));
list.value = language;
list.addEventListener("change", () => {
  store(list.value);
  applyLanguage(match(list.value));
});
