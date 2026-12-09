// Pure logic of a scene split in parts (scenes.md, rule 15; ADR 0027), tested with node --test.
import type { PlayerState } from "./api.ts";

type Image = PlayerState["images"][number];
type Part = NonNullable<PlayerState["parts"]>[number];
type Widgets = PlayerState["widgets"];

/** What the screen shows now: the images, the parts of a scene (null when it shows a playlist full screen) and the widgets. */
export interface Showing {
  images: readonly Image[];
  parts: readonly Part[] | null;
  rows: boolean;
  widgets: Widgets;
}

/**
 * What the slot `index` shows, or the screen's own playlist or scene when it is -1: a slot of a scene has its parts; a slot whose widgets
 * differ from the screen's has its own, empty when the scene has none (scenes.md, rule 11).
 */
export function showingOf(state: PlayerState, index: number): Showing {
  const slot = index >= 0 ? state.slots?.[index] : undefined;
  const parts = slot ? slot.parts ?? null : state.parts ?? null;
  const split = slot ? slot.split : state.split;
  return {
    images: slot ? slot.images : state.images,
    parts: parts && parts.length > 1 ? parts : null,
    rows: split === "rows",
    widgets: slot && slot.widgets != null ? slot.widgets : state.widgets,
  };
}

/** The contents of a loop and those of the parts of the scenes it plays as contents (rule 18). */
export function withScenes(images: readonly Image[]): Image[] {
  return images.flatMap((image) => [image, ...(image.scene?.parts ?? []).flatMap((part) => part.images)]);
}

/** Every content the state may show, the parts of its scenes included: their files are kept for the offline play (rule 15). */
export function everyImage(state: PlayerState): Image[] {
  const slots = state.slots ?? [];
  return withScenes([
    ...state.images,
    ...(state.parts ?? []).flatMap((part) => part.images),
    ...slots.flatMap((slot) => [...slot.images, ...(slot.parts ?? []).flatMap((part) => part.images)]),
  ]);
}

/** The widgets of every slot and of the screen: their feeds stay kept too. */
export function everyWidget(state: PlayerState): NonNullable<Widgets> {
  return [...(state.widgets ?? []), ...(state.slots ?? []).flatMap((slot) => slot.widgets ?? [])];
}
