// The sky icons of the weather (applications.md, rule 67): 8 skies, with a moon instead of the sun at night; drawn in colour so that
// they read from afar on a dark or a light widget. The back-office preview draws the same ones (preview.ts).

const sunColour = "#F7B500";
const moonColour = "#E9D58A";
const cloudColour = "#E3E9F0";
const darkCloud = "#9AA8B8";
const rainColour = "#4DA3FF";
const snowColour = "#FFFFFF";
const edge = "#7D8B9C";

function sun(x: number, y: number, r: number): string {
  const rays = Array.from({ length: 8 }, (_, k) => {
    const a = (k * Math.PI) / 4;
    const p = (d: number) => `${+(x + Math.cos(a) * d).toFixed(1)} ${+(y + Math.sin(a) * d).toFixed(1)}`;
    return `M${p(r * 1.4)}L${p(r * 1.85)}`;
  }).join("");
  return `<path d="${rays}" stroke="${sunColour}" stroke-width="${+(r / 3).toFixed(1)}" stroke-linecap="round"/><circle cx="${x}" cy="${y}" r="${r}" fill="${sunColour}"/>`;
}

function moon(x: number, y: number, r: number): string {
  return `<path d="M${x + r * 0.35} ${y - r}a${r} ${r} 0 1 0 ${r * 0.65} ${r * 1.55}a${r * 0.8} ${r * 0.8} 0 1 1 ${-r * 0.65} ${-r * 1.55}z" fill="${moonColour}"/>`;
}

function cloud(dx: number, dy: number, fill = cloudColour): string {
  return `<path transform="translate(${dx} ${dy})" d="M19 48h27a9 9 0 0 0 1-18a13 13 0 0 0-25-4a10 10 0 0 0-3 22z" fill="${fill}" stroke="${edge}" stroke-width="1.5"/>`;
}

function drops(colour: string, flakes: number[] = []): string {
  const lines = [18, 30, 42]
    .map((x, k) => (flakes.includes(k) ? `<circle cx="${x + 3}" cy="${50 + (k % 2) * 4}" r="3.2" fill="${snowColour}" stroke="${edge}" stroke-width="1"/>` : `<path d="M${x + 4} ${46 + (k % 2) * 3}l-3 8" stroke="${colour}" stroke-width="4" stroke-linecap="round"/>`))
    .join("");
  return lines;
}

function icon(sky: string, night: boolean): string {
  const light = (x: number, y: number, r: number) => (night ? moon(x, y, r) : sun(x, y, r));
  switch (sky) {
    case "clear":
      return night ? moon(30, 32, 18) : sun(32, 32, 12);
    case "partly":
      return light(24, 22, 9) + cloud(4, 6);
    case "cloudy":
      return cloud(-6, -6, darkCloud) + cloud(4, 4);
    case "fog":
      return cloud(0, -8) + `<path d="M14 48h36M18 56h28" stroke="${darkCloud}" stroke-width="4" stroke-linecap="round"/>`;
    case "rain":
      return cloud(0, -10) + drops(rainColour);
    case "sleet":
      return cloud(0, -10) + drops(rainColour, [1]);
    case "snow":
      return cloud(0, -10) + drops(rainColour, [0, 1, 2]);
    case "storm":
      return cloud(0, -10, darkCloud) + `<path d="M34 36l-8 13h7l-4 11l12-15h-7l5-9z" fill="${sunColour}"/>`;
    default:
      return cloud(0, 0);
  }
}

/** The SVG of a sky, day or night. */
export function skyIcon(sky: string, night: boolean): string {
  return `<svg class="wd-sky" viewBox="0 0 64 64" aria-hidden="true">${icon(sky, night)}</svg>`;
}

/** The skies a forecast gives. */
export const skies = ["clear", "partly", "cloudy", "fog", "rain", "sleet", "snow", "storm"] as const;
