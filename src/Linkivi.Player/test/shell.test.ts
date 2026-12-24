import { test } from "node:test";
import assert from "node:assert/strict";
import { shellOfAddress } from "../src/config.ts";

test("the Raspberry Pi gives its type and version in the address", () => {
  assert.deepEqual(shellOfAddress("?shell=raspberry&version=1.0.12"), { type: "raspberry", version: "1.0.12" });
});

test("a Raspberry Pi that can update itself says it", () => {
  assert.deepEqual(shellOfAddress("?shell=raspberry&version=1.0.500&update=auto"), { type: "raspberry", version: "1.0.500", update: "auto" });
  assert.deepEqual(shellOfAddress("?shell=raspberry&update=other"), { type: "raspberry" });
});

test("a plain browser gives nothing", () => {
  assert.equal(shellOfAddress(""), undefined);
});

test("only short plain words are taken", () => {
  assert.equal(shellOfAddress("?shell=<script>"), undefined);
  assert.deepEqual(shellOfAddress("?shell=raspberry&version=1.0<b>"), { type: "raspberry" });
});
