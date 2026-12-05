import { test } from "node:test";
import assert from "node:assert/strict";
import { keptByShell, NotKept, uniqueFiles, type NativeBridge } from "../src/native.ts";

function shell(shares: number[], localAfter: number): NativeBridge & { asked: number } {
  const bridge = {
    asked: 0,
    shell: () => "{}",
    keep: () => undefined,
    file: () => (bridge.asked++ >= localAfter ? "/player/kept/abc" : ""),
    share: () => shares.shift() ?? 0,
    report: () => undefined,
    forget: () => undefined,
  };
  return bridge;
}

const now = () => Promise.resolve();

test("a kept file gives its local address at once", async () => {
  const seen: number[] = [];
  assert.equal(await keptByShell(shell([], 0), "/m/1", (share) => seen.push(share), now), "/player/kept/abc");
  assert.deepEqual(seen, []);
});

test("while the shell downloads, the share is told until the file is kept", async () => {
  const seen: number[] = [];
  assert.equal(await keptByShell(shell([0.1, 0.42], 2), "/m/1", (share) => seen.push(share), now), "/player/kept/abc");
  assert.deepEqual(seen, [0.1, 0.42]);
});

test("a file the shell failed to download is skipped", async () => {
  await assert.rejects(keptByShell(shell([0.3, -1], 99), "/m/1", () => undefined, now), NotKept);
});

test("each file is kept once, in the order it is played", () => {
  assert.deepEqual(uniqueFiles(["/m/2", "/m/1", "/m/2", "/m/3"]), ["/m/2", "/m/1", "/m/3"]);
});
