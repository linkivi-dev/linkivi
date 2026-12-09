// The formats of a part of a scene (compositions.md, rule 2 bis): a narrow, half or wide column in landscape, a row in portrait, each with
// its size and a drawing that shows the part in the screen. The sizes follow SceneParts on the server: the long side 1920, the short side
// 1080, 4 px between the parts.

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

/** The screen in small, landscape or portrait like Paysage and Portrait, its first part (the format) filled, the others outlined. */
export function partDrawing(format: PartFormat): SVGSVGElement {
  const [w, hh] = format.portrait ? [14, 24] : [26, 16];
  const inner = format.portrait ? hh - 6 : w - 6;
  const total = format.weights.reduce((a, b) => a + b, 0);
  const gap = 1;
  const room = inner - gap * (format.weights.length - 1);
  let at = 3;
  const parts = format.weights.map((weight, index) => {
    const size = (room * weight) / total;
    const [x, y, pw, ph] = format.portrait ? [3, at, w - 6, size] : [at, 3, size, hh - 6];
    at += size + gap;
    return index === 0
      ? `<rect class="me" x="${x}" y="${y}" width="${pw}" height="${ph}"/>`
      : `<rect x="${x + 0.5}" y="${y + 0.5}" width="${Math.max(pw - 1, 0)}" height="${Math.max(ph - 1, 0)}"/>`;
  });
  const node = document.createElementNS("http://www.w3.org/2000/svg", "svg");
  node.setAttribute("viewBox", `0 0 ${w} ${hh}`);
  node.setAttribute("width", String(w));
  node.setAttribute("height", String(hh));
  node.setAttribute("class", `ce-part${format.portrait ? " port" : ""}`);
  node.setAttribute("aria-hidden", "true");
  node.innerHTML = `<rect class="frame" x="1" y="1" width="${w - 2}" height="${hh - 2}" rx="1.5"/>${parts.join("")}`;
  return node;
}
