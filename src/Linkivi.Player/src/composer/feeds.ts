// The feed of a Flux RSS element, read by the server (compositions.md, rule 11 ter; applications.md, rule 48): never by the browser on
// the feed's site. « Vérifier » reads it now; opening the composer takes the articles the server already keeps.
import type { FeedArticle } from "../feed/render.ts";
import { token } from "./upload.ts";

export interface FeedRead {
  status: "found" | "invalid" | "notAFeed" | "unreachable";
  title: string;
  articles: FeedArticle[];
}

export async function readFeed(address: string, check: boolean): Promise<FeedRead> {
  try {
    const answer = await fetch("/compositions/feed", {
      method: "POST",
      body: JSON.stringify({ address, check }),
      headers: { "Content-Type": "application/json", RequestVerificationToken: token() },
      credentials: "same-origin",
    });
    if (answer.ok) return (await answer.json()) as FeedRead;
  } catch {
    // No answer: said as unreachable.
  }
  return { status: "unreachable", title: "", articles: [] };
}
