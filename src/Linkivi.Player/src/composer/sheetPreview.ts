// The preview of a Google Sheets content in its window (applications.md, rule 128): the real values drawn by the player's own drawing,
// following the fields as they change; another tab or range is read again from the server. A click shows the next page.
import { drawTable, type TableShow } from "../sheet/render.ts";
import { pagesOf, updatedText, type SheetTable, type SheetTexts } from "../sheet/table.ts";
import { secondsOf, totalOf } from "./feedPreview.ts";

interface SheetData {
  title: string;
  lang: string;
  zone: string;
  texts: SheetTexts;
  table: { readAt: string | null; rows: SheetTable["rows"] } | null;
}

/** What the server answers for a tab and a range (GoogleFileEndpoints). */
interface Read {
  problem: string;
  readAt: string | null;
  rows: SheetTable["rows"];
}

function showOf(form: HTMLFormElement, title: string): TableShow {
  const value = (name: string) => (form.elements.namedItem(name) as RadioNodeList | HTMLInputElement | null)?.value ?? "";
  const on = (name: string) => (form.elements.namedItem(name) as HTMLInputElement | null)?.checked ?? false;
  return {
    title: value("Name").trim() || title,
    header: on("Header"),
    rowsPerPage: Math.max(3, Math.min(20, Number(value("Rows")) || 10)),
    secondsPerPage: secondsOf(value("Seconds")) || 15,
    time: on("Time"),
    look: value("Look") || "dark",
  };
}

/** A range as the server takes it (CellRange): « A1:E20 », « B2 » or « A:C ». */
const rangePattern = /^(\$?[a-z]{1,3}\$?[1-9]\d{0,5}(:\$?[a-z]{1,3}\$?[1-9]\d{0,5})?|\$?[a-z]{1,3}:\$?[a-z]{1,3})$/i;

/** The address of the table the fields ask for; null while the range is not written. */
function asked(form: HTMLFormElement): string | null {
  const field = (name: string) => (form.elements.namedItem(name) as RadioNodeList | HTMLInputElement | null)?.value ?? "";
  const range = field("Cells") === "range" ? field("Range").trim() : "";
  if (field("Cells") === "range" && !rangePattern.test(range)) return null;
  return `${form.dataset.table}?${new URLSearchParams({ file: form.dataset.file ?? "", tab: field("Tab"), range }).toString()}`;
}

/** « Lu aujourd’hui à 09 h 42 », as the page writes it. */
function readText(readAt: string, data: SheetData): string {
  const time = (text: string) => (data.lang === "fr" ? text.replace(/(\d+):(\d+)/, "$1 h $2") : text);
  return time(updatedText(readAt, new Date(), { SheetUpdated: data.texts.ReadToday, SheetUpdatedOn: data.texts.ReadOn }, data.lang, data.zone));
}

function wire(form: HTMLFormElement, stage: HTMLElement): void {
  const node = form.querySelector("[data-sheet-data]");
  if (!node?.textContent) return;
  const data = JSON.parse(node.textContent) as SheetData;
  let table = data.table;
  let page = 0;
  let timer = 0;
  let waiting = 0;
  let address = asked(form);

  const draw = () => {
    window.clearTimeout(timer);
    if (!stage.isConnected) return;
    const show = showOf(form, data.title);
    const pages = pagesOf(table?.rows.length ?? 0, show.header, show.rowsPerPage);
    const total = form.querySelector("[data-sheet-total]");
    if (total) total.textContent = totalOf(Math.max(1, pages), show.secondsPerPage);
    page = pages ? page % pages : 0;
    const label = form.querySelector<HTMLElement>("[data-sheet-page]");
    if (label) label.textContent = pages ? (label.dataset.template ?? "").replace("{0}", String(page + 1)).replace("{1}", String(pages)) : "";
    form.querySelector<HTMLElement>("[data-sheet-empty]")!.hidden = !table?.readAt || pages > 0;
    if (!table?.readAt || pages === 0) {
      stage.replaceChildren();
      return;
    }
    drawTable(stage, { show, table: { readAt: table.readAt, rows: table.rows }, page, texts: data.texts, lang: data.lang, zone: data.zone, now: new Date() });
    if (pages > 1) timer = window.setTimeout(() => { page += 1; draw(); }, Math.min(show.secondsPerPage, 5) * 1000);
  };

  const read = async () => {
    const wanted = asked(form);
    if (wanted === null || wanted === address) return;
    address = wanted;
    try {
      const response = await fetch(wanted, { cache: "no-store" });
      if (wanted !== address) return;
      if (!response.ok) throw new Error(`HTTP ${response.status}`);
      const answer = (await response.json()) as Read;
      if (wanted !== address) return;
      table = answer;
      page = 0;
      form.querySelectorAll<HTMLElement>("[data-sheet-problem]").forEach((note) => { note.hidden = note.dataset.sheetProblem !== answer.problem; });
      const told = form.querySelector("[data-sheet-read]");
      if (told) told.textContent = answer.readAt ? readText(answer.readAt, data) : "";
      draw();
    } catch {
      // Still the table shown; the next change asks again.
      if (wanted === address) address = null;
    }
  };

  const changed = () => {
    draw();
    window.clearTimeout(waiting);
    waiting = window.setTimeout(() => void read(), 400);
  };
  form.addEventListener("input", changed);
  form.addEventListener("change", changed);
  stage.addEventListener("click", () => { page += 1; draw(); });
  new ResizeObserver(() => draw()).observe(stage);
  draw();
}

const wired = new WeakSet<HTMLElement>();

/** Every Google Sheets window not yet wired. */
export function sheetPreviews(): void {
  document.querySelectorAll<HTMLElement>("[data-sheet-preview]").forEach((stage) => {
    const form = stage.closest("form");
    if (!form || wired.has(stage)) return;
    wired.add(stage);
    wire(form, stage);
  });
}
