import assert from "node:assert/strict";
import { test } from "node:test";
import { failedLately, framing, inPeriod, localDay, motionOf, retryFailedMs, skipped } from "../src/look.ts";

test("a content is shown on the first and the last day of its period", () => {
  const look = { from: "2026-12-01", to: "2026-12-31" };
  assert.equal(inPeriod(look, "2026-11-30"), false);
  assert.equal(inPeriod(look, "2026-12-01"), true);
  assert.equal(inPeriod(look, "2026-12-31"), true);
  assert.equal(inPeriod(look, "2027-01-01"), false);
});

test("a period with one bound limits one side only; none shows it every day", () => {
  assert.equal(inPeriod({ from: "2026-12-01" }, "2030-01-01"), true);
  assert.equal(inPeriod({ to: "2026-12-01" }, "2020-01-01"), true);
  assert.equal(inPeriod({}, "2026-12-01"), true);
});

test("the contents out of their period are skipped with those that failed", () => {
  const looks = [{}, { to: "2026-11-30" }, { from: "2026-12-02" }, {}];
  assert.deepEqual([...skipped(looks, new Set([3]), "2026-12-01")].sort(), [1, 2, 3]);
});

test("the day is the device's own", () => {
  assert.equal(localDay(new Date(2026, 0, 5, 23, 59)), "2026-01-05");
});

test("whole over a blurred copy by default, as before these settings", () => {
  assert.deepEqual(framing({}), { fit: "contain", position: "50% 50%", blur: true, color: null });
});

test("whole over a colour or black, filling around the point kept", () => {
  assert.deepEqual(framing({ background: "#0B1F3A" }), { fit: "contain", position: "50% 50%", blur: false, color: "#0B1F3A" });
  assert.deepEqual(framing({ background: "black" }), { fit: "contain", position: "50% 50%", blur: false, color: null });
  assert.deepEqual(framing({ fit: "fill", focusX: 30, focusY: 140 }), { fit: "cover", position: "30% 100%", blur: false, color: null });
});

test("only the two known motions are played", () => {
  assert.equal(motionOf({ motion: "zoom-in" }), "zoom-in");
  assert.equal(motionOf({ motion: "spin" }), null);
  assert.equal(motionOf({}), null);
});

test("a content that failed is skipped for a minute, then tried again", () => {
  const failed = new Map([[0, 1_000], [2, 30_000]]);
  assert.deepEqual([...failedLately(failed, 30_000)].sort(), [0, 2]);
  assert.deepEqual([...failedLately(failed, 1_000 + retryFailedMs)], [2]);
  assert.deepEqual([...failedLately(failed, 30_000 + retryFailedMs)], []);
});
