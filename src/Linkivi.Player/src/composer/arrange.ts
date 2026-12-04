// Geometry of the composer (compositions.md, rules 6, 8, 15 and 16): pure logic, tested with node --test.
import { round } from "../composition/page.ts";

export interface Box {
  id: string;
  x: number;
  y: number;
  w: number;
  h: number;
}

export type Side = "l" | "c" | "r" | "t" | "m" | "b";

/** The box on the page aligned to one of its sides or middles. */
export function alignOnPage(box: Box, side: Side, width: number, height: number): Partial<Box> {
  switch (side) {
    case "l":
      return { x: 0 };
    case "c":
      return { x: round((width - box.w) / 2) };
    case "r":
      return { x: round(width - box.w) };
    case "t":
      return { y: 0 };
    case "m":
      return { y: round((height - box.h) / 2) };
    case "b":
      return { y: round(height - box.h) };
  }
}

/** The bounds around several boxes. */
export function bounds(boxes: readonly Box[]): { x: number; y: number; w: number; h: number } {
  const left = Math.min(...boxes.map((b) => b.x));
  const top = Math.min(...boxes.map((b) => b.y));
  const right = Math.max(...boxes.map((b) => b.x + b.w));
  const bottom = Math.max(...boxes.map((b) => b.y + b.h));
  return { x: left, y: top, w: right - left, h: bottom - top };
}

/** Each box aligned on the others: their common left, centre, right, top, middle or bottom. */
export function alignTogether(boxes: readonly Box[], side: Side): Map<string, Partial<Box>> {
  const all = bounds(boxes);
  const moves = new Map<string, Partial<Box>>();
  boxes.forEach((b) => moves.set(b.id, alignOnPage({ ...b, x: b.x - all.x, y: b.y - all.y }, side, all.w, all.h)));
  moves.forEach((move, id) => {
    if (move.x !== undefined) move.x = round(move.x + all.x);
    if (move.y !== undefined) move.y = round(move.y + all.y);
    moves.set(id, move);
  });
  return moves;
}

/** Equal gaps between the boxes, from the first to the last along the axis (three boxes at least). */
export function distribute(boxes: readonly Box[], axis: "h" | "v"): Map<string, Partial<Box>> {
  const moves = new Map<string, Partial<Box>>();
  if (boxes.length < 3) return moves;
  const key = axis === "h" ? "x" : "y";
  const size = axis === "h" ? "w" : "h";
  const sorted = [...boxes].sort((a, b) => a[key] - b[key]);
  const first = sorted[0]!;
  const last = sorted[sorted.length - 1]!;
  const used = sorted.reduce((sum, b) => sum + b[size], 0);
  const gap = (last[key] + last[size] - first[key] - used) / (sorted.length - 1);
  let at = first[key];
  sorted.forEach((b) => {
    moves.set(b.id, { [key]: round(at) });
    at += b[size] + gap;
  });
  return moves;
}

/** The boxes side by side with this gap: in a row when they are wider than tall together, otherwise in a column. */
export function spaceBy(boxes: readonly Box[], gap: number): Map<string, Partial<Box>> {
  const all = bounds(boxes);
  const row = all.w >= all.h;
  const key = row ? "x" : "y";
  const size = row ? "w" : "h";
  const moves = new Map<string, Partial<Box>>();
  let at = all[key];
  [...boxes].sort((a, b) => a[key] - b[key]).forEach((b) => {
    moves.set(b.id, { [key]: round(at) });
    at += b[size] + gap;
  });
  return moves;
}

/** The boxes in a grid of about square shape, in their reading order, with this gap. */
export function grid(boxes: readonly Box[], gap: number): Map<string, Partial<Box>> {
  const moves = new Map<string, Partial<Box>>();
  if (boxes.length === 0) return moves;
  const all = bounds(boxes);
  const columns = Math.ceil(Math.sqrt(boxes.length));
  const cellW = Math.max(...boxes.map((b) => b.w));
  const cellH = Math.max(...boxes.map((b) => b.h));
  [...boxes].sort((a, b) => a.y - b.y || a.x - b.x).forEach((b, index) => {
    moves.set(b.id, { x: round(all.x + (index % columns) * (cellW + gap)), y: round(all.y + Math.floor(index / columns) * (cellH + gap)) });
  });
  return moves;
}

/** Every box as wide (or as tall) as the largest. */
export function sameSize(boxes: readonly Box[], dimension: "w" | "h"): Map<string, Partial<Box>> {
  const largest = Math.max(...boxes.map((b) => b[dimension]));
  return new Map(boxes.map((b) => [b.id, { [dimension]: largest }]));
}

export interface Snap {
  dx: number;
  dy: number;
  /** The lines to draw, in page pixels: vertical at x, horizontal at y. */
  xs: number[];
  ys: number[];
}

/**
 * Where a moving box sticks (rule 16): its edges or centre come within `reach` page pixels of an edge or the centre of the page or of
 * another box; returns the shift to apply and the guides to draw.
 */
export function snap(moving: Box, others: readonly Box[], width: number, height: number, reach: number): Snap {
  const targetsX = [0, width / 2, width, ...others.reduce<number[]>((all, o) => all.concat([o.x, o.x + o.w / 2, o.x + o.w]), [])];
  const targetsY = [0, height / 2, height, ...others.reduce<number[]>((all, o) => all.concat([o.y, o.y + o.h / 2, o.y + o.h]), [])];
  const pick = (edges: number[], targets: number[]) => {
    let best: { shift: number; at: number } | null = null;
    for (const edge of edges) {
      for (const target of targets) {
        const shift = target - edge;
        if (Math.abs(shift) <= reach && (best === null || Math.abs(shift) < Math.abs(best.shift))) best = { shift, at: target };
      }
    }
    return best;
  };
  const x = pick([moving.x, moving.x + moving.w / 2, moving.x + moving.w], targetsX);
  const y = pick([moving.y, moving.y + moving.h / 2, moving.y + moving.h], targetsY);
  return { dx: x?.shift ?? 0, dy: y?.shift ?? 0, xs: x ? [x.at] : [], ys: y ? [y.at] : [] };
}

/** The box after dragging one corner by (dx, dy); `keep` keeps its proportions; never smaller than `min`. */
export function resizeBox(box: Box, corner: "nw" | "ne" | "sw" | "se", dx: number, dy: number, keep: boolean, min = 8): Box {
  let { x, y, w, h } = box;
  const west = corner === "nw" || corner === "sw";
  const north = corner === "nw" || corner === "ne";
  let nw = Math.max(min, west ? w - dx : w + dx);
  let nh = Math.max(min, north ? h - dy : h + dy);
  if (keep) {
    const ratio = w / h;
    if (nw / nh > ratio) nh = nw / ratio;
    else nw = nh * ratio;
  }
  if (west) x = x + w - nw;
  if (north) y = y + h - nh;
  w = nw;
  h = nh;
  return { id: box.id, x: round(x), y: round(y), w: round(w), h: round(h) };
}

/** The angle, in degrees from -180 to 180, of the pointer around the centre (the handle sits under the box); steps of 15° with Maj. */
export function angle(cx: number, cy: number, px: number, py: number, steps: boolean): number {
  let degrees = (Math.atan2(py - cy, px - cx) * 180) / Math.PI - 90;
  if (degrees > 180) degrees -= 360;
  if (degrees < -180) degrees += 360;
  if (steps) degrees = Math.round(degrees / 15) * 15;
  return round(degrees === -180 ? 180 : degrees);
}

/** As `resizeBox`, for a box turned by `rot` degrees: the pointer moves in the box's own axes, and the opposite corner stays where it is. */
export function resizeTurned(box: Box, rot: number, corner: "nw" | "ne" | "sw" | "se", dx: number, dy: number, keep: boolean, min = 8): Box {
  if (!rot) return resizeBox(box, corner, dx, dy, keep, min);
  const r = (rot * Math.PI) / 180;
  const cos = Math.cos(r);
  const sin = Math.sin(r);
  const sized = resizeBox(box, corner, dx * cos + dy * sin, -dx * sin + dy * cos, keep, min);
  const sx = corner === "nw" || corner === "sw" ? 1 : -1;
  const sy = corner === "nw" || corner === "ne" ? 1 : -1;
  const turn = (x: number, y: number) => ({ x: x * cos - y * sin, y: x * sin + y * cos });
  const before = turn((sx * box.w) / 2, (sy * box.h) / 2);
  const anchorX = box.x + box.w / 2 + before.x;
  const anchorY = box.y + box.h / 2 + before.y;
  const after = turn((sx * sized.w) / 2, (sy * sized.h) / 2);
  const cx = anchorX - after.x;
  const cy = anchorY - after.y;
  return { id: box.id, x: round(cx - sized.w / 2), y: round(cy - sized.h / 2), w: sized.w, h: sized.h };
}

/** The boxes a frame drawn on the page touches. */
export function within(boxes: readonly Box[], frame: { x: number; y: number; w: number; h: number }): string[] {
  return boxes.filter((b) => b.x < frame.x + frame.w && b.x + b.w > frame.x && b.y < frame.y + frame.h && b.y + b.h > frame.y).map((b) => b.id);
}
