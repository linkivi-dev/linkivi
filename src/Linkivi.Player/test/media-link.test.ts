import assert from "node:assert/strict";
import { test } from "node:test";
import { fromStoreOrServer, isMediaAddress } from "../src/api.ts";

const media = "/api/player/v1/media/0193f6a2-7c1d-7e00-9a3b-112233445566";

type Call = { url: string; token: string | null };

function fakeFetch(answers: Record<string, () => Response>, calls: Call[]): typeof fetch {
  return (async (input: string | URL | Request, init?: RequestInit) => {
    const url = String(input);
    const headers = (init?.headers ?? {}) as Record<string, string>;
    calls.push({ url, token: headers.Authorization ?? null });
    const answer = answers[url];
    if (!answer) throw new TypeError("network");
    return answer();
  }) as typeof fetch;
}

test("a feed image is not a media address", () => {
  assert.equal(isMediaAddress(media), true);
  assert.equal(isMediaAddress("/api/player/v1/feeds/abc/images/12"), false);
});

test("a media in the object store is downloaded there, without the token", async () => {
  const calls: Call[] = [];
  const get = fakeFetch(
    {
      [`${media}/link`]: () => Response.json({ url: "https://s3.example/linkivi/a.jpg?X-Amz-Signature=1" }),
      "https://s3.example/linkivi/a.jpg?X-Amz-Signature=1": () => new Response("image"),
    },
    calls,
  );
  const response = await fromStoreOrServer("secret", media, get);
  assert.equal(await response.text(), "image");
  assert.deepEqual(calls.map((c) => [c.url, c.token]), [
    [`${media}/link`, "Bearer secret"],
    ["https://s3.example/linkivi/a.jpg?X-Amz-Signature=1", null],
  ]);
});

test("a media on the server's disk, or a store that fails, is downloaded from the server", async () => {
  const calls: Call[] = [];
  const onDisk = fakeFetch({ [`${media}/link`]: () => Response.json({ url: null }), [media]: () => new Response("disk") }, calls);
  assert.equal(await (await fromStoreOrServer("secret", media, onDisk)).text(), "disk");

  const refused = fakeFetch(
    {
      [`${media}/link`]: () => Response.json({ url: "https://s3.example/a.jpg" }),
      "https://s3.example/a.jpg": () => new Response("expired", { status: 403 }),
      [media]: () => new Response("server"),
    },
    [],
  );
  assert.equal(await (await fromStoreOrServer("secret", media, refused)).text(), "server");

  const oldServer = fakeFetch({ [`${media}/link`]: () => new Response("", { status: 404 }), [media]: () => new Response("old") }, []);
  assert.equal(await (await fromStoreOrServer("secret", media, oldServer)).text(), "old");
});
