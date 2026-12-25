// The font of Linkivi inside a page: shown apart, a page can fetch no file of Linkivi. A font that does not come leaves the one of the device.
const weights = [400, 500, 700];

let fonts: Promise<string> | null = null;

export function pageFonts(): Promise<string> {
  fonts ??= Promise.all(weights.map(face)).then((faces) => {
    // Asked again by the next page once the network is back.
    if (faces.includes("")) fonts = null;
    return faces.join("");
  });
  return fonts;
}

async function face(weight: number): Promise<string> {
  try {
    const response = await fetch(`/fonts/ibm-plex-sans-latin-${weight}-normal.woff2`);
    if (!response.ok) return "";
    let bytes = "";
    for (const byte of new Uint8Array(await response.arrayBuffer())) bytes += String.fromCharCode(byte);
    return `@font-face{font-family:"IBM Plex Sans";font-weight:${weight};font-display:swap;src:url("data:font/woff2;base64,${btoa(bytes)}") format("woff2")}`;
  } catch {
    return "";
  }
}
