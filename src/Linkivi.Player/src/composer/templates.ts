// The eight templates of the composer (compositions.md, rules 2, 3 and 5): a landscape and a portrait layout each, set to the page's size.
import { resize, round, type Element, type Page } from "../composition/page.ts";

export type Topic = "info" | "welcome" | "event" | "promo" | "signs";

export interface Template {
  key: string;
  topic: Topic;
  make(w: number, h: number, t: (key: string) => string): Page;
}

type Draw = (t: (key: string) => string) => { bg: string; els: Omit<Element, "id">[] };

let next = 0;
const flat = <T>(lists: T[][]): T[] => lists.reduce<T[]>((all, list) => all.concat(list), []);
const box = (type: Element["type"], x: number, y: number, w: number, h: number): Omit<Element, "id"> => ({ type, x, y, w, h, rot: 0, opacity: 1 });
const text = (x: number, y: number, w: number, words: string, size: number, color: string, weight = 400, align: Element["align"] = "left"): Omit<Element, "id"> =>
  ({ ...box("text", x, y, w, round(size * 1.15)), text: words, font: "plex", size, weight, align, spacing: "normal", color });
const rect = (x: number, y: number, w: number, h: number, fill: string, radius = 0, kind: Element["kind"] = "rect"): Omit<Element, "id"> => ({ ...box("shape", x, y, w, h), kind, fill, radius });
const image = (x: number, y: number, w: number, h: number, radius = 0): Omit<Element, "id"> => ({ ...box("image", x, y, w, h), media: null, fit: "fill", radius });
const qr = (x: number, y: number, side: number): Omit<Element, "id"> => ({ ...box("qr", x, y, side, side), url: "https://example.com", color: "#0B1F3A", back: "#FFFFFF" });
const sign = (name: string, x: number, y: number, side: number, color: string): Omit<Element, "id"> => ({ ...box("icon", x, y, side, side), icon: name, color });

function build(width: number, height: number, draw: Draw, t: (key: string) => string): Page {
  const drawn = draw(t);
  return { v: 1, w: width, h: height, bg: drawn.bg, guides: true, els: drawn.els.map((el) => ({ ...el, id: `t${++next}` })) };
}

/** A template from its two layouts, put at the size asked: the closer layout, then resized in proportion. */
function template(key: string, topic: Topic, land: Draw, port: Draw): Template {
  return {
    key,
    topic,
    make(w, h, t) {
      const page = w >= h ? build(1920, 1080, land, t) : build(1080, 1920, port, t);
      return page.w === w && page.h === h ? page : resize(page, w, h);
    },
  };
}

const navy = "#0B1F3A";
const white = "#FFFFFF";
const amber = "#F2A81D";
const soft = "#C9D4E2";

export const templates: readonly Template[] = [
  template("Welcome", "welcome",
    (t) => ({ bg: navy, els: [image(1040, 108, 768, 864, 3), rect(115, 300, 134, 14, amber), text(115, 350, 840, t("TplWelcomeTitle"), 96, white, 700), text(115, 600, 800, t("TplWelcomeText"), 40, soft), qr(115, 760, 170), text(310, 790, 460, t("TplScan"), 30, soft)] }),
    (t) => ({ bg: navy, els: [image(86, 115, 908, 806, 3), rect(86, 1000, 150, 14, amber), text(86, 1050, 908, t("TplWelcomeTitle"), 96, white, 700), text(86, 1340, 908, t("TplWelcomeText"), 44, soft), qr(86, 1540, 220), text(346, 1580, 640, t("TplScan"), 36, soft)] })),
  template("Information", "info",
    (t) => ({ bg: "#F5F7FA", els: [rect(0, 0, 1920, 194, "#2F6FAD"), text(150, 60, 1200, t("TplInfoBand"), 56, white, 700), text(150, 320, 1100, t("TplInfoTitle"), 88, navy, 700), text(150, 480, 1100, t("TplInfoText"), 40, "#5A6B80"), sign("info", 1380, 320, 380, navy)] }),
    (t) => ({ bg: "#F5F7FA", els: [rect(0, 0, 1080, 260, "#2F6FAD"), text(86, 90, 908, t("TplInfoBand"), 64, white, 700), sign("info", 340, 420, 400, navy), text(86, 920, 908, t("TplInfoTitle"), 88, navy, 700, "center"), text(86, 1180, 908, t("TplInfoText"), 44, "#5A6B80", 400, "center")] })),
  template("Event", "event",
    (t) => ({ bg: "#3B1F5E", els: [image(0, 0, 880, 1080), text(1040, 260, 760, t("TplEventTitle"), 96, white, 700), rect(1040, 520, 380, 150, amber, 10), text(1060, 550, 340, t("TplEventDate"), 64, navy, 700, "center"), text(1040, 740, 760, t("TplEventPlace"), 40, "#C9B6E4")] }),
    (t) => ({ bg: "#3B1F5E", els: [image(0, 0, 1080, 860), text(86, 960, 908, t("TplEventTitle"), 104, white, 700), rect(86, 1260, 460, 170, amber, 10), text(106, 1295, 420, t("TplEventDate"), 72, navy, 700, "center"), text(86, 1500, 908, t("TplEventPlace"), 48, "#C9B6E4")] })),
  template("Offer", "promo",
    (t) => ({ bg: "#C8372D", els: [text(150, 260, 900, t("TplOfferTitle"), 120, white, 700), text(150, 560, 800, t("TplOfferText"), 44, "#FBE4E2"), image(1150, 150, 620, 780, 50)] }),
    (t) => ({ bg: "#C8372D", els: [image(190, 140, 700, 700, 50), text(86, 940, 908, t("TplOfferTitle"), 120, white, 700, "center"), text(86, 1300, 908, t("TplOfferText"), 48, "#FBE4E2", 400, "center")] })),
  template("Wayfinding", "signs",
    (t) => ({ bg: white, els: [
      rect(150, 160, 1620, 220, "#1E8E5A", 8), sign("arrow-right", 1560, 200, 140, white), text(220, 225, 1200, t("TplWayOne"), 72, white, 700),
      rect(150, 440, 1620, 220, "#2F6FAD", 8), sign("arrow-up", 1560, 480, 140, white), text(220, 505, 1200, t("TplWayTwo"), 72, white, 700),
      rect(150, 720, 1100, 200, "#E3E8EE", 8), sign("elevator", 200, 750, 140, navy), text(380, 780, 840, t("TplWayThree"), 56, navy)] }),
    (t) => ({ bg: white, els: [
      rect(86, 220, 908, 360, "#1E8E5A", 8), sign("arrow-right", 800, 330, 140, white), text(136, 330, 640, t("TplWayOne"), 72, white, 700),
      rect(86, 660, 908, 360, "#2F6FAD", 8), sign("arrow-up", 800, 770, 140, white), text(136, 770, 640, t("TplWayTwo"), 72, white, 700),
      rect(86, 1100, 908, 300, "#E3E8EE", 8), sign("elevator", 136, 1180, 140, navy), text(316, 1210, 640, t("TplWayThree"), 56, navy)] })),
  template("Programme", "info",
    (t) => ({ bg: "#F0F3F7", els: [text(115, 90, 1200, t("TplProgTitle"), 80, navy, 700),
      ...flat([0, 1, 2, 3].map((i) => [rect(115, 280 + i * 180, 1690, 140, white, 6), rect(115, 280 + i * 180, 12, 140, "#2F6FAD"), text(170, 320 + i * 180, 220, ["09:00", "11:00", "14:00", "16:30"][i]!, 48, "#2F6FAD", 700), text(440, 320 + i * 180, 1300, t(`TplProgItem${i + 1}`), 48, navy)]))] }),
    (t) => ({ bg: "#F0F3F7", els: [text(86, 140, 908, t("TplProgTitle"), 88, navy, 700),
      ...flat([0, 1, 2, 3].map((i) => [rect(86, 420 + i * 330, 908, 280, white, 6), rect(86, 420 + i * 330, 14, 280, "#2F6FAD"), text(150, 460 + i * 330, 820, ["09:00", "11:00", "14:00", "16:30"][i]!, 56, "#2F6FAD", 700), text(150, 560 + i * 330, 820, t(`TplProgItem${i + 1}`), 48, navy)]))] })),
  template("Newcomer", "welcome",
    (t) => ({ bg: "#FFF7E6", els: [image(150, 170, 580, 740, 50), text(880, 330, 900, t("TplNewTitle"), 96, navy, 700), rect(880, 560, 160, 10, "#B7791F"), text(880, 610, 900, t("TplNewText"), 44, "#7A4F12")] }),
    (t) => ({ bg: "#FFF7E6", els: [image(240, 160, 600, 760, 50), text(86, 1040, 908, t("TplNewTitle"), 96, navy, 700, "center"), rect(460, 1300, 160, 10, "#B7791F"), text(86, 1360, 908, t("TplNewText"), 48, "#7A4F12", 400, "center")] })),
  template("Headline", "info",
    (t) => ({ bg: "#0F2340", els: [image(0, 0, 1920, 670), text(115, 740, 1400, t("TplNewsTitle"), 88, white, 700), text(115, 900, 1400, t("TplNewsText"), 40, "#9AAABD")] }),
    (t) => ({ bg: "#0F2340", els: [image(0, 0, 1080, 1080), text(86, 1160, 908, t("TplNewsTitle"), 96, white, 700), text(86, 1500, 908, t("TplNewsText"), 48, "#9AAABD")] })),
];

export const topics: readonly Topic[] = ["info", "welcome", "event", "promo", "signs"];
