import assert from "node:assert/strict";
import { test } from "node:test";
import { countdownPace, countdownView, instantOf, unitsOf } from "../src/countdown.ts";
import { isQrLink, qrSvg } from "../src/qr.ts";

const fr = unitsOf("j|h|min|s|J-{0}");
const zone = "Europe/Zurich";

test("a moment is read at the company's time, summer and winter", () => {
  assert.equal(instantOf("2027-03-01T09:00", zone), Date.UTC(2027, 2, 1, 8, 0));
  assert.equal(instantOf("2027-07-01T09:00", zone), Date.UTC(2027, 6, 1, 7, 0));
  assert.equal(instantOf("2027-03-01T09:00", "UTC"), Date.UTC(2027, 2, 1, 9, 0));
  assert.equal(instantOf("1.3.2027", zone), null);
  assert.equal(instantOf("", zone), null);
});

test("the time left shows days, hours and minutes, the days left out on the last day", () => {
  const at = "2027-03-13T09:00";
  const now = new Date(Date.UTC(2027, 2, 1, 4, 32));
  assert.deepEqual(countdownView({ at }, now, zone, fr), { kind: "count", parts: [["12", "j"], ["03", "h"], ["28", "min"]] });
  const lastDay = new Date(Date.UTC(2027, 2, 13, 5, 30, 10));
  assert.deepEqual(countdownView({ at, display: "dhms" }, lastDay, zone, fr), { kind: "count", parts: [["02", "h"], ["29", "min"], ["50", "s"]] });
});

test("« J-12 » counts the days of the calendar, at the company's time", () => {
  const now = new Date(Date.UTC(2027, 2, 1, 23, 30));
  assert.deepEqual(countdownView({ at: "2027-03-13T09:00", display: "days" }, now, zone, fr), { kind: "days", text: "J-11" });
  assert.deepEqual(countdownView({ at: "2027-03-13T09:00", display: "days" }, now, "UTC", unitsOf("d|h|min|s|D-{0}")), { kind: "days", text: "D-12" });
});

test("after the date, the countdown hides, or shows its text until midnight", () => {
  const at = "2027-03-13T09:00";
  const later = new Date(Date.UTC(2027, 2, 13, 15, 0));
  const nextDay = new Date(Date.UTC(2027, 2, 13, 23, 30));
  assert.equal(countdownView({ at }, later, zone, fr), null);
  assert.deepEqual(countdownView({ at, after: "text", done: "C'est aujourd'hui !" }, later, zone, fr), { kind: "after", text: "C'est aujourd'hui !" });
  assert.equal(countdownView({ at, after: "text", done: "C'est aujourd'hui !" }, nextDay, zone, fr), null);
  assert.equal(countdownView({ at, after: "text", done: " " }, later, zone, fr), null);
  assert.equal(countdownView({ at: "" }, later, zone, fr), null);
});

test("the countdown changes each second only with the seconds shown", () => {
  assert.equal(countdownPace("dhms"), 1000);
  assert.equal(countdownPace("dhm"), 10_000);
  assert.equal(countdownPace(undefined), 10_000);
});

test("a QR code holds an http or https link of 500 characters at most, black on white", () => {
  assert.ok(isQrLink("https://horizon-sa.ch/visite"));
  assert.ok(isQrLink("http://horizon-sa.ch"));
  assert.ok(!isQrLink("horizon-sa.ch"));
  assert.ok(!isQrLink("javascript:alert(1)"));
  assert.ok(!isQrLink(`https://horizon-sa.ch/${"a".repeat(480)}`));
  assert.ok(!isQrLink(null));
  assert.match(qrSvg("https://horizon-sa.ch", "#000"), /<rect [^>]*fill="#fff"\/><path d="M[^"]+" fill="#000"\/>/);
});

test("an hour skipped in spring and an unknown zone still give a moment", () => {
  const skipped = instantOf("2027-03-28T02:30", zone);
  assert.ok(skipped !== null && skipped >= Date.UTC(2027, 2, 28, 0, 30) && skipped <= Date.UTC(2027, 2, 28, 1, 30));
  assert.equal(instantOf("2027-03-01T09:00", "Nowhere/Unknown"), new Date(2027, 2, 1, 9, 0).getTime());
});

test("a QR code holds a link in ASCII, accents and all", () => {
  assert.equal(qrSvg("https://horizon-sa.ch/offre-é"), qrSvg("https://horizon-sa.ch/offre-%C3%A9"));
});
