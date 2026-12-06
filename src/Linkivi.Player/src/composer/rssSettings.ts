// The settings of a Flux RSS element (compositions.md, rule 11 ter; maquettes/applications-flux-rss.html, C1 to C3): the feed and
// « Vérifier », the presentation, the articles, what is shown, the text, the background. What does not apply to the presentation is not shown.
import { fonts, isLink, type Element, type FeedPresentation, type FontKey, type Speed } from "../composition/page.ts";
import { help, iconBar, row, section, segmented, select, stepper, swatches } from "./controls.ts";
import { h, icon, t } from "./dom.ts";
import type { Editor } from "./editor.ts";

function feedBlock(editor: Editor, el: Element, set: (patch: Partial<Element>) => void): HTMLElement {
  const address = (el.url ?? "").trim();
  const read = address ? editor.feedRead(address) : undefined;
  const wrong = address !== "" && (!isLink(address) || (read !== undefined && read.status !== "found"));
  const input = h("input", { class: `ce-input${wrong ? " is-invalid" : ""}`, type: "url", value: el.url ?? "", maxlength: 500, placeholder: "https://", "aria-label": t("FeedAddress") });
  const check = () => {
    const typed = input.value.trim();
    if (typed !== address) set({ url: typed });
    if (isLink(typed)) void editor.readFeed(typed, true);
  };
  input.addEventListener("change", check);
  input.addEventListener("keydown", (event) => {
    if (event.key === "Enter") input.blur();
    event.stopPropagation();
  });
  const line = !address
    ? help(t("FeedHelp"))
    : !isLink(address) ? h("p", { class: "ce-feed-err" }, icon("alert", true), h("span", {}, t("FeedInvalid")))
    : read === undefined ? help(t("FeedReading"))
    : read.status === "found" ? h("p", { class: "ce-feed-ok", "data-feed-found": true }, icon("check-circle", true), t("FeedFound", read.title, read.articles.length))
    : h("p", { class: "ce-feed-err" }, icon("alert", true), h("span", {}, t(read.status === "notAFeed" ? "FeedNotAFeed" : read.status === "invalid" ? "FeedInvalid" : "FeedUnreachable")));
  return section(t("Feed"),
    h("div", { class: "ce-row" }, input, h("button", { type: "button", class: "btn btn-secondary btn-small", onclick: check }, t("Check"))),
    line);
}

function shows(el: Element, set: (patch: Partial<Element>) => void): HTMLElement {
  const box = (key: "showImage" | "showSummary" | "showDate" | "showSource", words: string) => {
    const input = h("input", { type: "checkbox", checked: !!el[key] });
    input.addEventListener("change", () => set({ [key]: input.checked }));
    return h("label", {}, input, words);
  };
  const ticker = el.pres === "ticker";
  return h("div", { class: "ce-checks" },
    ticker ? null : box("showImage", t("ShowImage")), ticker ? null : box("showSummary", t("ShowSummary")),
    box("showDate", t("ShowDate")), box("showSource", t("ShowSource")));
}

export function rssSettings(editor: Editor, el: Element, set: (patch: Partial<Element>) => void, live: (patch: Partial<Element>) => void): HTMLElement[] {
  const pres = el.pres ?? "list";
  const presentations: [FeedPresentation, string][] = [["article", t("PresArticle")], ["list", t("PresList")], ["ticker", t("PresTicker")]];
  return [
    h("div", { class: "ce-kind" }, h("span", { class: "k is-rss" }, icon("rss", true)), t("KindRss")),
    feedBlock(editor, el, set),
    section(t("Presentation"), h("div", { class: "ce-pres", role: "group", "aria-label": t("Presentation") },
      ...presentations.map(([key, words]) => h("button", { type: "button", class: key === pres ? "on" : "", "aria-pressed": String(key === pres), onclick: () => set({ pres: key }) }, words)))),
    section(t("Articles"),
      row(t("Count"), stepper(t("Count"), el.count ?? 5, 1, 20, 1, "", (count) => set({ count }))),
      pres === "article" ? row(t("Duration"), stepper(t("Duration"), el.seconds ?? 10, 1, 3600, 1, "s", (seconds) => set({ seconds }))) : null,
      pres === "article" ? help(t("PerArticle")) : null,
      pres === "ticker" ? row(t("Speed"), segmented<Speed>(t("Speed"), [["slow", t("Slow")], ["normal", t("NormalSpeed")], ["fast", t("Fast")]], el.speed ?? "normal", (speed) => set({ speed }))) : null),
    section(t("Show"), shows(el, set)),
    section(t("KindText"),
      row(t("Font"), select(t("Font"), (Object.keys(fonts) as FontKey[]).map((key) => [key, fonts[key].label, `font-family:${fonts[key].family}`] as [FontKey, string, string]), el.font ?? "plex", (font) => set({ font }))),
      row(t("Size"), stepper(t("Size"), el.size ?? 40, 8, 1000, 4, "px", (size) => set({ size }))),
      row(t("Alignment"), iconBar([["left", "tx-l", t("TextLeft")], ["center", "tx-c", t("TextCenter")], ["right", "tx-r", t("TextRight")]], el.align ?? "left", (align) => set({ align }))),
      row(t("Colour"), swatches(t("Colour"), editor.page, el.color, (color) => set({ color }), (color) => live({ color })))),
    section(t("Background"),
      segmented(t("Background"), [["none", t("Transparent")], ["colour", t("ColourFill")]], el.fill ? "colour" : "none", (choice) => {
        if (choice === "colour") return set({ fill: el.fill ?? "#0B1F3A" });
        delete el.fill;
        editor.store.commit();
      }, true),
      el.fill ? swatches(t("Background"), editor.page, el.fill, (fill) => set({ fill }), (fill) => live({ fill })) : null),
  ];
}
