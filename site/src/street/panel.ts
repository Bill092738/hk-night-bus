// "Try a street": loads the game's generator (C#, compiled to WebAssembly by
// scripts/build-street.sh), lets it build the street of a number, and shows
// it. Nothing is asked of any server: the visitor's browser does the work.
import signs from "../../../assets/textures/signs.json";
import blades from "../assets/signs_v.webp";
import wides from "../assets/signs_h.webp";
import { StreetView, type Mode } from "./view.ts";

export interface Facts {
  seed: number;
  number: string;
  destination: string;
  length: number;
  houses: number;
  signs: number;
  shops: number;
  turns: number;
  stops: { at: number; name: string; english: string }[];
  events: { at: number; kind: "Crossing" | "Taxi" | "Works" | "Dark" }[];
}
interface Generator {
  Make(seed: number): string;
  GetFaces(): Uint8Array<ArrayBuffer>;
  GetLights(): Uint8Array<ArrayBuffer>;
  GetWay(): Uint8Array<ArrayBuffer>;
}

let generator: Promise<Generator> | undefined;
let view: StreetView | undefined;

async function load(): Promise<Generator> {
  const url = new URL("street/_framework/dotnet.js", document.baseURI).href;
  const { dotnet } = await import(/* @vite-ignore */ url);
  const { getAssemblyExports, getConfig } = await dotnet.create();
  const exports = await getAssemblyExports(getConfig().mainAssemblyName);
  return exports.NightBus.Site.Street;
}

/** Builds and shows the street of a seed. */
export async function ride(canvas: HTMLCanvasElement, seed: number, onStops: StreetView["onStops"]): Promise<Facts> {
  view ??= new StreetView(canvas, {
    vertical: signs.vertical.map((s) => s.light),
    horizontal: signs.horizontal.map((s) => s.light),
  }, { blades, wides });
  view.onStops = onStops;
  generator ??= load();
  generator.catch(() => (generator = undefined));     // so that another try is possible
  const make = await generator;
  // Let the browser paint the "building" state before the work begins.
  await new Promise((done) => setTimeout(done, 30));
  const facts = JSON.parse(make.Make(seed)) as Facts;
  const numbers = (b: Uint8Array<ArrayBuffer>) => new Float32Array(b.slice().buffer);
  view.show({ faces: numbers(make.GetFaces()), lights: numbers(make.GetLights()), way: numbers(make.GetWay()), stops: facts.stops.map((s) => s.at) });
  return facts;
}

export function setMode(mode: Mode): void {
  if (view) {
    view.mode = mode;
    view.wake();
  }
}
export function setPaused(paused: boolean): void {
  if (view) {
    view.paused = paused;
    view.wake();
  }
}
/** For looking at a certain place: ?s=300 */
export function goTo(s: number): void {
  if (view) {
    view.s = s;
  }
}
