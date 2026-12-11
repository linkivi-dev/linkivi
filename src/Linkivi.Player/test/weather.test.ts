import { test } from "node:test";
import assert from "node:assert/strict";
import { dateAt, degrees, hourAt, weatherView, windOf, type Forecast } from "../src/weather/forecast.ts";
import { skies, skyIcon } from "../src/weather/sky.ts";

const hour = (iso: string, temperature: number, sky = "partly", night = false) => ({ at: iso, temperature, sky, night, wind: 14, rain: 0.4, humidity: 81 });
const forecast: Forecast = {
  readAt: "2026-12-11T09:00:00Z",
  hours: [hour("2026-12-11T09:00:00Z", 8.4, "rain"), hour("2026-12-11T10:00:00Z", 9.6), hour("2026-12-13T00:00:00Z", -0.4, "clear", true), hour("2026-12-13T06:00:00Z", 1)],
  days: [
    { date: "2026-12-11", min: 4.6, max: 11.2, sky: "rain" },
    { date: "2026-12-12", min: 3, max: 13, sky: "clear" },
    { date: "2026-12-13", min: -2, max: 6, sky: "snow" },
    { date: "2026-12-14", min: 0, max: 7, sky: "cloudy" },
    { date: "2026-12-15", min: 1, max: 8, sky: "storm" },
  ],
};

test("the current hour is the last one that started, while it lasts (applications.md, rule 69)", () => {
  assert.equal(hourAt(forecast, new Date("2026-12-11T08:59:00Z")), null);
  assert.equal(hourAt(forecast, new Date("2026-12-11T09:30:00Z"))?.temperature, 8.4);
  assert.equal(hourAt(forecast, new Date("2026-12-11T10:10:00Z"))?.temperature, 9.6);
  assert.equal(hourAt(forecast, new Date("2026-12-13T05:59:00Z"))?.night, true);
  assert.equal(hourAt(forecast, new Date("2026-12-13T11:59:00Z"))?.temperature, 1);
  assert.equal(hourAt(forecast, new Date("2026-12-13T12:00:00Z")), null);
  assert.equal(hourAt(null, new Date()), null);
});

test("temperatures and wind in °C·km/h or °F·mph", () => {
  assert.equal(degrees(8.4, "c"), "8°");
  assert.equal(degrees(-0.4, "c"), "0°");
  assert.equal(degrees(20, "f"), "68°");
  assert.equal(windOf(14.4, "c"), "14 km/h");
  assert.equal(windOf(16.09, "f"), "10 mph");
});

test("the days are cut at the company's time", () => {
  assert.equal(dateAt(new Date("2026-12-11T23:30:00Z"), "Europe/Zurich"), "2026-12-12");
  assert.equal(dateAt(new Date("2026-12-11T23:30:00Z"), "UTC"), "2026-12-11");
});

test("now: sky, temperature, lowest and highest of today; days: the 3 next ones (rules 66 and 67)", () => {
  const now = new Date("2026-12-11T09:30:00Z");
  const view = weatherView({ show: "now", minMax: true, wind: false, unit: "c" }, forecast, now, "Europe/Zurich", "fr");
  assert.deepEqual(view, { sky: "rain", night: false, temperature: "8°", min: "5°", max: "11°", wind: null, days: [] });
  const days = weatherView({ show: "days", minMax: false, wind: true, unit: "c" }, forecast, now, "Europe/Zurich", "fr")!;
  assert.equal(days.min, null);
  assert.equal(days.wind, "14 km/h");
  assert.deepEqual(days.days.map((d) => [d.name, d.sky, d.max]), [["sam.", "clear", "13°"], ["dim.", "snow", "6°"], ["lun.", "cloudy", "7°"]]);
  assert.equal(weatherView({ show: "now" }, forecast, new Date("2026-12-14T00:00:00Z"), "UTC"), null);
});

test("each sky has its icon, a moon at night", () => {
  const drawn = new Set(skies.map((sky) => skyIcon(sky, false)));
  assert.equal(drawn.size, skies.length);
  assert.notEqual(skyIcon("clear", true), skyIcon("clear", false));
  assert.match(skyIcon("rain", false), /^<svg class="wd-sky" viewBox="0 0 64 64"/);
});

test("the full page names the sky, at night too, and gives the rain in mm or inches (applications.md, rules 72 and 73)", async () => {
  const { rainOf, skyWords } = await import("../src/weather/page.ts");
  const texts = { SkyClear: "Ensoleillé", SkyClearNight: "Ciel clair", SkyRain: "Pluie" };
  assert.equal(skyWords("clear", false, texts), "Ensoleillé");
  assert.equal(skyWords("clear", true, texts), "Ciel clair");
  assert.equal(skyWords("rain", true, texts), "Pluie");
  assert.equal(skyWords("fog", false, texts), "");
  assert.equal(rainOf(0.44, "c"), "0.4 mm");
  assert.equal(rainOf(0, "c"), "0 mm");
  assert.equal(rainOf(2.54, "f"), "0.10 in");
});
