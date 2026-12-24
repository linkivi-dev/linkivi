import { test } from "node:test";
import assert from "node:assert/strict";
import { activeSlot, applies, isAwake, localTime, sleepsByHand } from "../src/agenda.ts";

const weekdays = 0b0011111;
const lunch = { days: weekdays, start: 690, end: 840 };
const night = { days: 0b1111111, start: 1200, end: 420 };
const at = (day: string, weekday: number, hour: number, minute = 0) => ({ day, weekday, minute: hour * 60 + minute });

test("a slot applies on its days, from its start included to its end excluded", () => {
  assert.equal(applies(lunch, at("2026-12-03", 3, 11, 30)), true);
  assert.equal(applies(lunch, at("2026-12-03", 3, 13, 59)), true);
  assert.equal(applies(lunch, at("2026-12-03", 3, 14)), false);
  assert.equal(applies(lunch, at("2026-12-05", 5, 12)), false);
});

test("a slot that ends before it starts goes past midnight into the next day", () => {
  const fridayOnly = { days: 0b0010000, start: 1200, end: 420 };
  assert.equal(applies(fridayOnly, at("2026-12-04", 4, 22)), true);
  assert.equal(applies(fridayOnly, at("2026-12-05", 5, 6, 59)), true);
  assert.equal(applies(fridayOnly, at("2026-12-05", 5, 7)), false);
  assert.equal(applies(fridayOnly, at("2026-12-04", 4, 3)), false);
});

test("the period counts on the day the slot starts, both ends included", () => {
  const winter = { days: 0b1111111, start: 1200, end: 420, from: "2026-12-01", to: "2026-12-31" };
  assert.equal(applies(winter, at("2026-12-31", 3, 21)), true);
  assert.equal(applies(winter, at("2027-01-01", 4, 2)), true);
  assert.equal(applies(winter, at("2027-01-01", 4, 21)), false);
  assert.equal(applies(winter, at("2026-12-01", 1, 2)), false);
});

test("the first slot that applies wins, none means the screen's own playlist", () => {
  assert.equal(activeSlot([lunch, night], at("2026-12-03", 3, 12)), 0);
  assert.equal(activeSlot([lunch, night], at("2026-12-03", 3, 23)), 1);
  assert.equal(activeSlot([lunch, night], at("2026-12-03", 3, 16)), -1);
  assert.equal(activeSlot(undefined, at("2026-12-03", 3, 16)), -1);
});

test("the time is read in the company's time zone", () => {
  const moment = new Date("2026-12-03T23:30:00Z");
  assert.deepEqual(localTime(moment, "Europe/Zurich"), { day: "2026-12-04", weekday: 4, minute: 30 });
  assert.deepEqual(localTime(moment, "America/New_York"), { day: "2026-12-03", weekday: 3, minute: 18 * 60 + 30 });
});

test("a screen switched back on skips its standbys until the given moment, then sleeps again", () => {
  const sleep = { days: 0b1111111, start: 1200, end: 390, sleep: true };
  const slots = [sleep, night];
  assert.equal(activeSlot(slots, at("2026-12-03", 3, 21)), 0);
  assert.equal(activeSlot(slots, at("2026-12-03", 3, 21), true), 1);
  assert.equal(isAwake("2026-12-03T22:00:00Z", new Date("2026-12-03T21:59:00Z")), true);
  assert.equal(isAwake("2026-12-03T22:00:00Z", new Date("2026-12-03T22:00:00Z")), false);
  assert.equal(isAwake(null, new Date()), false);
});

test("a standby asked by hand lasts until its end, or until someone wakes the screen", () => {
  const now = new Date("2026-12-23T12:00:00Z");
  assert.equal(sleepsByHand(null, now), false);
  assert.equal(sleepsByHand({}, now), true);
  assert.equal(sleepsByHand({ until: "2026-12-24T06:00:00Z" }, now), true);
  assert.equal(sleepsByHand({ until: "2026-12-23T12:00:00Z" }, now), false);
});
