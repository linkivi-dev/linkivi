import { test } from "node:test";
import assert from "node:assert/strict";
import qrcode from "qrcode-generator";
import { connectLink, qrSvg } from "../src/code.ts";

test("the QR code leads to « Connecter un écran » with the code typed", () => {
  assert.equal(connectLink("https://app.linkivi.example", "482913"), "https://app.linkivi.example/screens?connect=true&code=482913");
});

test("the QR code is dark on white with a quiet zone", () => {
  const svg = qrSvg("https://app.linkivi.example/screens?connect=true&code=482913");
  const code = qrcode(0, "M");
  code.addData("https://app.linkivi.example/screens?connect=true&code=482913");
  code.make();
  const size = code.getModuleCount() + 4;
  assert.match(svg, new RegExp(`viewBox="0 0 ${size} ${size}"`));
  assert.match(svg, /fill="#fff"/);
  assert.match(svg, /^<svg[^>]*><rect[^>]*\/><path d="M2 2h1v1h-1z/);
});
