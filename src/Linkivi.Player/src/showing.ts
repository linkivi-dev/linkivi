// How a content of the loop may end without being shown (players.md, rule 12).

/**
 * A feed without any article, a weather without the current hour or a table without any row: its content is skipped, without counting as broken (applications.md,
 * rules 52, 75 and 128).
 */
export class NoArticle extends Error {}

/** A content that got ready after the loop moved on (its file came too late): it is not shown over the one that came after it. */
export class TooLate extends Error {}

/** How long a content may take to show (download included) before it is skipped, then tried again a minute later (players.md, rule 12). */
const showingTimeoutMs = 3 * 60_000;

/** The content shown, or an error once it took too long: a content that never shows must not stop the loop. */
export function watched<T>(showing: Promise<T>): Promise<T> {
  let timer = 0;
  const late = new Promise<never>((_, reject) => {
    timer = window.setTimeout(() => reject(new Error("The content took too long to show.")), showingTimeoutMs);
  });
  return Promise.race([showing, late]).finally(() => window.clearTimeout(timer));
}
