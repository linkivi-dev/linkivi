import assert from "node:assert/strict";
import { test } from "node:test";
import { PageBlocked } from "../src/page/frame.ts";
import { HtmlLayers } from "../src/page/layers.ts";

/** Just enough of a browser for a frame that never says anything. */
function browser(): void {
  const node = () => ({ style: {}, className: "", classList: { contains: () => true }, setAttribute: () => undefined, addEventListener: () => undefined, append: () => undefined, remove: () => undefined });
  Object.assign(globalThis, {
    document: { createElement: node, hidden: false },
    window: { addEventListener: () => undefined, removeEventListener: () => undefined, setTimeout, setInterval, clearInterval },
    ResizeObserver: class {
      observe(): void {}
      disconnect(): void {}
    },
    fetch: async () => ({ ok: false }),
  });
}

const read = async () => ({ html: "", css: "", js: "", files: {} });
const settle = () => new Promise((done) => setImmediate(done));

function layers(): HtmlLayers {
  browser();
  return new HtmlLayers({ insertBefore: () => undefined } as unknown as HTMLElement, {} as HTMLElement);
}

test("a page that never answers is blocked, one whose part of a scene ends meanwhile is not", async (t) => {
  t.mock.timers.enable({ apis: ["setInterval", "setTimeout"] });
  const [silent, ended] = [layers(), layers()];
  const outcomes = [silent, ended].map((part) => part.ready("/a", { reload: true, muted: false }, read, () => undefined).catch((error: unknown) => error));
  await settle();
  t.mock.timers.tick(2000);
  ended.dispose();
  t.mock.timers.tick(20_000);
  const [first, second] = await Promise.all(outcomes);
  assert.ok(first instanceof PageBlocked);
  assert.ok(second instanceof Error && !(second instanceof PageBlocked));
  assert.equal(ended.layers.length, 0);
});

test("a part that ends while its page loads blames no page", async () => {
  const ended = layers();
  const loading = ended.ready("/c", { reload: true, muted: false }, read, () => assert.fail("not blocked"));
  ended.dispose();
  await assert.rejects(loading, /has ended/);
});
