/** How each content comes in, and in how many milliseconds (applications.md, rules 39, 39 bis and 43). */
export interface Transition {
  mode: "fade" | "slide" | "fade-black" | "none";
  milliseconds: number;
}

/** At the normal speed; transitions.js, the preview of the back office, plays the same ones. */
const usual = { fade: 800, slide: 600, "fade-black": 1000, none: 0 } as const;

const shares: Record<string, number> = { slow: 2, fast: 0.5 };

/** What the player does for a content that says nothing: a feed, the weather, a composition. */
export const plainFade: Transition = { mode: "fade", milliseconds: usual.fade };

/** The transition of a content, at most half of the time it stays: what lasts a second is still seen. A word the player does not know is « fade », « normal ». */
export function transitionOf(item: { transition?: string | null; transitionSpeed?: string | null; durationSeconds: number }): Transition {
  const name = item.transition;
  const mode = name === "slide" || name === "fade-black" || name === "none" ? name : "fade";
  const asked = usual[mode] * (shares[item.transitionSpeed ?? ""] ?? 1);
  return { mode, milliseconds: Math.min(asked, item.durationSeconds * 500) };
}
