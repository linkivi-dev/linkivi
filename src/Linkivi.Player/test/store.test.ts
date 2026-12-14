import { test } from "node:test";
import assert from "node:assert/strict";
import { kept } from "../src/store.ts";

/** A cache that, like the browser's, reads the body itself as it writes it; it can refuse writes like a full storage. */
class FakeCache {
  readonly files = new Map<string, Blob>();
  refuse = false;

  async match(url: string): Promise<Response | undefined> {
    const file = this.files.get(url);
    return file ? new Response(file) : undefined;
  }

  async put(url: string, response: Response): Promise<void> {
    const body = await response.blob();
    if (this.refuse) throw new DOMException("full", "QuotaExceededError");
    this.files.set(url, body);
  }
}

function useCache(cache: FakeCache | undefined): void {
  (globalThis as { caches?: unknown }).caches = cache ? { open: async () => cache } : undefined;
}

function counting(text: string): { fetch: () => Promise<Response>; calls: () => number } {
  let calls = 0;
  return {
    fetch: async () => {
      calls++;
      return new Response(text);
    },
    calls: () => calls,
  };
}

test("a downloaded file is written to the device and read back from it", async () => {
  const cache = new FakeCache();
  useCache(cache);
  const server = counting("video");
  const file = await kept("/v1.mp4", server.fetch);
  assert.equal(await file.text(), "video");
  assert.equal(await cache.files.get("/v1.mp4")?.text(), "video");
  assert.equal(await (await kept("/v1.mp4", server.fetch)).text(), "video");
  assert.equal(server.calls(), 1);
});

test("a file the device refuses to keep is downloaded again to be shown", async () => {
  const cache = new FakeCache();
  cache.refuse = true;
  useCache(cache);
  const server = counting("video");
  assert.equal(await (await kept("/v2.mp4", server.fetch)).text(), "video");
  assert.equal(server.calls(), 2);
  assert.equal(cache.files.size, 0);
});

test("without storage the file comes from the network once", async () => {
  useCache(undefined);
  const server = counting("image");
  assert.equal(await (await kept("/i3.jpg", server.fetch)).text(), "image");
  assert.equal(server.calls(), 1);
});

test("a file asked again while it downloads tells its share to the second caller too", async () => {
  useCache(new FakeCache());
  let report: (share: number) => void = () => undefined;
  let finish: () => void = () => undefined;
  const fetch = (onShare: (share: number) => void) =>
    new Promise<Response>((done) => {
      report = onShare;
      finish = () => done(new Response("video"));
    });
  const first = kept("/v4.mp4", fetch);
  await new Promise((done) => setTimeout(done, 0));
  const shares: number[] = [];
  const second = kept("/v4.mp4", fetch, (share) => shares.push(share));
  await new Promise((done) => setTimeout(done, 0));
  report(0.4);
  report(0.9);
  finish();
  assert.equal(await (await second).text(), "video");
  assert.equal(await (await first).text(), "video");
  assert.deepEqual(shares, [0.4, 0.9]);
});
