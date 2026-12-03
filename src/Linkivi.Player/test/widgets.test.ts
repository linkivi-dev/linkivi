import assert from "node:assert/strict";
import { test } from "node:test";
import { bandsOf, clockText, runSeconds, tickerLine, type Widget } from "../src/widgets.ts";

const clock = (over: Partial<Widget> = {}): Widget => ({ kind: "clock", place: "bottom-right", size: "medium", look: "dark", face: "digital", date: "short", hour24: true, ...over });

test("the messages of a scrolling text go on one line, empty lines left out", () => {
  assert.equal(tickerLine("Bienvenue\n\n  Réunion à 14 h  \n"), "Bienvenue   •   Réunion à 14 h");
  assert.equal(tickerLine(null), "");
});

test("a band takes its room at the top or the bottom, a corner takes none", () => {
  assert.deepEqual(bandsOf([clock(), { ...clock(), kind: "ticker", place: "band-bottom" }]), { top: false, bottom: true });
  assert.deepEqual(bandsOf([clock({ place: "band-top" })]), { top: true, bottom: false });
  assert.deepEqual(bandsOf([]), { top: false, bottom: false });
});

test("a scrolling text runs the same distance each second whatever its length", () => {
  assert.equal(runSeconds(2600, 1000, "normal"), 20);
  assert.equal(runSeconds(5200, 1000, "normal"), 40);
  assert.equal(runSeconds(1600, 1000, "slow"), 20);
  assert.equal(runSeconds(10, 1000, "fast"), 4);
  assert.equal(runSeconds(2600, 1000, "unknown"), 20);
});

test("the clock shows the company's time, not the device's", () => {
  const now = new Date("2026-12-03T13:32:00Z");
  const zurich = clockText(clock(), now, "Europe/Zurich", "fr-CH");
  assert.equal(zurich.time, "14:32");
  assert.equal(zurich.hour, 14);
  assert.equal(zurich.minute, 32);
  assert.equal(clockText(clock({ hour24: false }), now, "America/New_York", "en-US").time, "8:32 AM");
  assert.equal(clockText(clock({ date: "none" }), now, "UTC", "fr-CH").date, "");
  assert.match(clockText(clock({ date: "long" }), now, "Europe/Zurich", "fr-CH").date, /jeudi 3 décembre/);
});
