// A Google Sheets table drawn full screen (applications.md, rule 128; maquettes/applications-google.html, section 7): the same drawing in
// the player and in the back-office's preview.
import { pagesOf, pillsOf, updatedText, type SheetCell, type SheetTable, type SheetTexts } from "./table.ts";

export interface TableShow {
  title: string;
  header: boolean;
  rowsPerPage: number;
  secondsPerPage: number;
  time: boolean;
  look: string;
}

export interface TableDrawing {
  show: TableShow;
  table: SheetTable;
  /** The page shown, from 0. */
  page: number;
  texts: SheetTexts;
  lang: string;
  zone: string | undefined;
  now: Date;
}

/** The rows a page is laid out for at least: a table of two rows does not stretch over the whole screen. */
const fewestRows = 6;

/** The smallest the text gets to make a wide table fit, against its normal size. */
const smallest = 0.4;

function el(tag: string, className: string, text?: string): HTMLElement {
  const node = document.createElement(tag);
  node.className = className;
  if (text !== undefined) node.textContent = text;
  return node;
}

function cellOf(tag: string, cell: SheetCell, align: string | null | undefined, asSheet: boolean, pill: boolean): HTMLElement {
  const node = el(tag, align === "right" || align === "center" ? `is-${align}` : "");
  const text = el("span", pill ? "sheet-pill" : "sheet-text", cell.text);
  if (asSheet || pill) {
    const coloured = pill ? text : node;
    if (cell.back) coloured.style.backgroundColor = cell.back;
    coloured.style.color = cell.ink ?? "#000000";
  }
  if (cell.bold) node.classList.add("is-bold");
  node.append(text);
  return node;
}

function tableOf(drawing: TableDrawing, shown: readonly (readonly SheetCell[])[], titles: readonly SheetCell[] | null): HTMLElement {
  const asSheet = drawing.show.look === "sheet";
  const table = el("table", "");
  if (titles) {
    const row = el("tr", "");
    // Titles without a side of their own follow the values under them: figures are on the right in Google Sheets, their title is not.
    titles.forEach((cell, column) => row.append(cellOf("th", cell, cell.align ?? shown[0]?.[column]?.align, asSheet, false)));
    const head = el("thead", "");
    head.append(row);
    table.append(head);
  }
  const body = el("tbody", "");
  for (const cells of shown) {
    const pills = asSheet ? [] : pillsOf(cells);
    const row = el("tr", "");
    cells.forEach((cell, column) => row.append(cellOf("td", cell, cell.align, asSheet, pills[column] ?? false)));
    body.append(row);
  }
  table.append(body);
  return table;
}

/** Draws the page in `box`, which must be on the document: a wide or long table gets smaller letters until it fits. */
export function drawTable(box: HTMLElement, drawing: TableDrawing): void {
  const { show, table } = drawing;
  const width = box.clientWidth || window.innerWidth;
  const height = box.clientHeight || window.innerHeight;
  const titles = show.header ? table.rows[0] ?? null : null;
  const rows = show.header ? table.rows.slice(1) : table.rows;
  const pages = pagesOf(table.rows.length, show.header, show.rowsPerPage);
  const shown = rows.slice(drawing.page * show.rowsPerPage, (drawing.page + 1) * show.rowsPerPage);
  const look = ["light", "color", "sheet"].includes(show.look) ? show.look : "dark";
  const root = el("div", `sheet sheet-${look}${height > width ? " is-portrait" : ""}`);
  root.style.fontSize = `${width / 100}px`;
  const area = el("div", "sheet-area");
  const grid = tableOf(drawing, shown, titles);
  area.append(grid);
  root.append(el("div", "sheet-title", show.title), area);
  if (show.time || pages > 1) {
    const foot = el("div", "sheet-foot");
    foot.append(el("span", "", show.time ? updatedText(table.readAt, drawing.now, drawing.texts, drawing.lang, drawing.zone) : ""), el("span", "", pages > 1 ? `${drawing.page + 1} / ${pages}` : ""));
    root.append(foot);
  }
  box.replaceChildren(root);
  // Every page has rows of the same height, the last one too.
  const lines = Math.max(fewestRows, Math.min(show.rowsPerPage, rows.length)) + (titles ? 1 : 0);
  grid.querySelectorAll("tr").forEach((row) => { row.style.height = `${area.clientHeight / lines}px`; });
  for (let size = 1; size > smallest && (grid.offsetHeight > area.clientHeight + 1 || grid.offsetWidth > area.clientWidth + 1); ) {
    size *= 0.94;
    area.style.fontSize = `${size}em`;
  }
}
