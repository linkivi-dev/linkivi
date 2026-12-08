// The formats of a part of a scene (compositions.md, rule 2 bis): a narrow, half or wide column in landscape, a row in portrait, each with
// its size and a drawing that shows the part in the screen. The sizes follow SceneParts on the server: the long side 1920, the short side
// 1080, 4 px between the parts.
import { h } from "./dom.ts";

export interface PartFormat {
  key: string;
  w: number;
  h: number;
  portrait: boolean;
  weights: number[];
  use: string;
}

function length(weights: number[], index: number): number {
  const inner = 1920 - 4 * (weights.length - 1);
  return Math.round((inner * weights[index]!) / weights.reduce((a, b) => a + b, 0));
}

function part(key: string, portrait: boolean, weights: number[], use: string): PartFormat {
  const long = length(weights, 0);
  return { key, portrait, weights, use, w: portrait ? 1080 : long, h: portrait ? long : 1080 };
}

export const partFormats: readonly PartFormat[] = [
  part("col1", false, [1, 2], "PartUse1"), part("col2", false, [1, 1], "PartUse2"), part("col3", false, [2, 1], "PartUse3"),
  part("row1", true, [1, 2], "PartUse1"), part("row2", true, [1, 1], "PartUse2"), part("row3", true, [2, 1], "PartUse3"),
];

export function partOf(w: number, hh: number): PartFormat | undefined {
  return partFormats.find((f) => f.w === w && f.h === hh);
}

/** The screen in small, its first part (the format) in the accent colour. */
export function partDrawing(format: PartFormat): HTMLElement {
  return h("span", { class: `ce-part${format.portrait ? " port" : ""}`, "aria-hidden": "true" },
    ...format.weights.map((weight, index) => h("i", { class: index === 0 ? "me" : "", style: `flex:${weight}` })));
}
