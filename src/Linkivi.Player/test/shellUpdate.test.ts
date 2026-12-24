import { test } from "node:test";
import assert from "node:assert/strict";
import { Unauthorized, type PlayerUpdateNews } from "../src/api.ts";
import { followUpdate, newsOfUpdate } from "../src/shellUpdate.ts";

test("what a shell says of its update becomes news for the server", () => {
  assert.deepEqual(newsOfUpdate("downloading:42"), { state: "downloading", percent: 42, reason: null });
  assert.deepEqual(newsOfUpdate("downloading:"), { state: "downloading", percent: 0, reason: null });
  assert.deepEqual(newsOfUpdate("installing"), { state: "installing", percent: 100, reason: null });
  assert.deepEqual(newsOfUpdate("confirm"), { state: "confirm", percent: 100, reason: null });
  assert.deepEqual(newsOfUpdate("failed:download"), { state: "failed", percent: 0, reason: "download" });
  assert.equal(newsOfUpdate(""), null);
});

/** Reads the states one after the other, a second apart; the last one stays. */
async function follow(states: string[], answer: (news: PlayerUpdateNews) => Promise<boolean> | boolean, seconds: number) {
  const told: string[] = [];
  let turn = 0;
  const over = new Error("over");
  await followUpdate(
    () => states[Math.min(turn, states.length - 1)],
    async (news) => {
      told.push(`${news.state}:${news.percent}`);
      return answer(news);
    },
    async () => {
      if (++turn >= seconds) throw over;
    },
    () => turn * 1000,
  ).catch((error) => assert.equal(error, over));
  return { told, turn };
}

test("each step is told once, a slow download every 30 seconds, and a failure ends it", async () => {
  assert.deepEqual((await follow(["downloading:0", "downloading:0", "installing"], () => true, 100)).told, ["downloading:0", "installing:100"]);
  assert.equal((await follow(["downloading:7"], () => true, 61)).told.length, 3);
  assert.deepEqual(await follow(["", "failed:install"], () => true, 100), { told: ["failed:0"], turn: 1 });
});

test("a cut is said again, a server that gave up is left alone", async () => {
  let cuts = 2;
  const cut = await follow(["confirm"], () => (cuts-- > 0 ? Promise.reject(new Error("offline")) : true), 10);
  assert.equal(cut.told.length, 3);
  assert.equal((await follow(["installing"], () => false, 10)).turn, 0);
  assert.equal((await follow(["installing"], () => Promise.reject(new Unauthorized()), 10)).turn, 0);
});
