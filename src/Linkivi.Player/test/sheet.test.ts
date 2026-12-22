import { test } from "node:test";
import assert from "node:assert/strict";
import { isColoured, pagesOf, pillsOf, tableOf, tableRefreshMs, updatedText, type SheetCell, type SheetTable } from "../src/sheet/table.ts";

const cell = (text: string, back: string | null = null): SheetCell => ({ text, back, ink: null, bold: false, align: null });

test("the rows make pages, the titles not counted (applications.md, rule 128)", () => {
  assert.equal(pagesOf(8, true, 10), 1);
  assert.equal(pagesOf(12, true, 10), 2);
  assert.equal(pagesOf(10, false, 10), 1);
  assert.equal(pagesOf(1, true, 10), 0);
  assert.equal(pagesOf(0, false, 10), 0);
});

test("white and grey are no colour", () => {
  assert.equal(isColoured(null), false);
  assert.equal(isColoured("#FFFFFF"), false);
  assert.equal(isColoured("#D0D0D0"), false);
  assert.equal(isColoured("#CDE9D8"), true);
});

test("only a cell with a colour of its own is a pill, not a line coloured from end to end", () => {
  assert.deepEqual(pillsOf([cell("08:30"), cell("Alpha"), cell("En cours", "#F2A81D")]), [false, false, true]);
  assert.deepEqual(pillsOf([cell("08:30", "#D9EAD3"), cell("Alpha", "#D9EAD3"), cell("Annulé", "#F6C9C5")]), [false, false, true]);
  assert.deepEqual(pillsOf([cell("08:30", "#D9EAD3"), cell("Alpha", "#D9EAD3")]), [false, false]);
  assert.deepEqual(pillsOf([cell("Ouvert", "#CDE9D8"), cell("Siège", "#FFFFFF")]), [true, false]);
  assert.deepEqual(pillsOf([cell("08:30"), cell("", "#F2A81D"), cell("Alpha")]), [false, false, false]);
});

test("the time of the reading is the company's, with the day when it is not today", () => {
  const texts = { SheetUpdated: "Mis à jour à {0}", SheetUpdatedOn: "Mis à jour le {0} à {1}" };
  const now = new Date("2026-12-22T09:00:00Z");
  assert.equal(updatedText("2026-12-22T08:42:00Z", now, texts, "fr", "Europe/Zurich"), "Mis à jour à 09:42");
  assert.equal(updatedText("2026-12-21T23:30:00Z", now, texts, "fr", "Europe/Zurich"), "Mis à jour à 00:30");
  assert.equal(updatedText("2026-12-21T08:42:00Z", now, texts, "fr", "Europe/Zurich"), "Mis à jour le 21 déc. à 09:42");
});

test("the values are asked again after 2 minutes, and the kept ones stay without network", async () => {
  const store = new Map<string, string>();
  const table: SheetTable = { readAt: "2026-12-22T08:42:00Z", rows: [[cell("A")]] };
  let calls = 0;
  let down = false;
  Object.assign(globalThis, {
    localStorage: { getItem: (k: string) => store.get(k) ?? null, setItem: (k: string, v: string) => store.set(k, v) },
    fetch: () => {
      calls++;
      return down ? Promise.reject(new Error("no network")) : Promise.resolve(new Response(JSON.stringify(table)));
    },
  });
  assert.deepEqual(await tableOf("t", "/tables/a", 1000), table);
  await tableOf("t", "/tables/a", 1000 + tableRefreshMs - 1);
  assert.equal(calls, 1);
  down = true;
  assert.deepEqual(await tableOf("t", "/tables/a", 1000 + tableRefreshMs), table);
  assert.equal(calls, 2);
  assert.equal(await tableOf("t", "/tables/b", 1000), null);
});
