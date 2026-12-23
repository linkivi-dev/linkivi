import { Stage } from "../src/Linkivi.Player/src/views.ts";
const log = (text: string) => void fetch("/log?" + encodeURIComponent(text));
window.onerror = (message) => log("ERREUR " + message);
window.onunhandledrejection = (event) => log("REJET " + event.reason);
const native = (window as any).LinkiviNative;
log("H.264 du navigateur: " + document.createElement("video").canPlayType('video/mp4; codecs="avc1.640028"') + " " + innerWidth + "x" + innerHeight + " dpr " + devicePixelRatio);
HTMLMediaElement.prototype.canPlayType = () => "";
const wait = (ms: number) => new Promise((done) => setTimeout(done, ms));
const urls = ["/a.mp4", "/b.mp4", "/faux.mp4", "/c.mp4"].map((path) => location.origin + path);
const kept = async (url: string) => {
  for (;;) {
    const path = native.file(url);
    if (path) return path;
    await wait(300);
  }
};
(async () => {
  native.keep("essai", JSON.stringify(urls));
  const [a, b, faux, c] = [await kept(urls[0]!), await kept(urls[1]!), await kept(urls[2]!), await kept(urls[3]!)];
  const stage = new Stage(document.getElementById("app")!, "Hors ligne");
  const band = document.createElement("div");
  band.style.cssText = "position:absolute;left:0;right:0;bottom:0;height:12%;background:rgba(200,30,30,.7);color:#fff;font:bold 40px sans-serif;z-index:9";
  band.textContent = "Bandeau au-dessus";
  document.querySelector(".stage")!.append(band);
  const step = async (name: string, run: () => Promise<void>, ms: number) => {
    try { await run(); log("OK " + name); } catch (error) { log("ECHEC " + name + " : " + (error as Error).message); }
    await wait(ms);
    log("PHOTO " + name);
    await wait(4000);
  };
  const clip = (start: number, end: number | null) => ({ start, end, volume: 100, seconds: 60 });
  const etat = (name: string) => {
    log(name + " " + [1, 2].map((id) => native.videoState(id)).join(" | "));
    log("fonds " + JSON.stringify([...document.querySelectorAll<HTMLElement>(".stage > .backdrop, .stage > .layer")].map((n) => [n.className, getComputedStyle(n).opacity, n.style.clipPath.slice(0, 90), n.style.backgroundImage.length])));
  };
  await step("1a-debut", () => stage.showVideo(a, clip(2, null), {}), 2500);
  etat("1a");
  await step("1b-plus-tard", async () => {}, 100);
  await step("1c-carree-floutee", () => stage.showVideo(c, clip(0, null), {}), 2500);
  etat("1c");
  await step("2-remplit-extrait-court", () => stage.showVideo(b, clip(1, 4), { fit: "fill" }), 6000);
  stage.turn(90);
  await step("3-tournee-90", () => stage.showVideo(a, clip(0, null), { background: "#1a7f37" }), 2500);
  stage.turn(0, true);
  await step("4-miroir", () => stage.showVideo(b, clip(0, null), {}), 2500);
  stage.turn(0);
  await step("5-fichier-illisible", () => stage.showVideo(faux, clip(0, null), {}), 1500);
  const videos = [...document.querySelectorAll(".stage > .layer")] as any[];
  log("etats " + JSON.stringify(videos.filter((v) => v.still).map((v) => [v.currentTime, v.duration, v.paused, v.ended])));
  log("FIN");
})();
