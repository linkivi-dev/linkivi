// A QR code drawn as an SVG path (the code screen, the QR code widget and its back-office preview).
import qrcode from "qrcode-generator";

/** The QR code of `text` as an SVG path, `ink` on white, with a quiet zone of 2 modules. A link is written in ASCII (Punycode, %XX). */
export function qrSvg(text: string, ink = "#0b1f3a"): string {
  const code = qrcode(0, "M");
  code.addData(isQrLink(text) ? new URL(text).href : text);
  code.make();
  const count = code.getModuleCount();
  const size = count + 4;
  let path = "";
  for (let row = 0; row < count; row++) {
    for (let col = 0; col < count; col++) {
      if (code.isDark(row, col)) path += `M${col + 2} ${row + 2}h1v1h-1z`;
    }
  }
  return `<svg viewBox="0 0 ${size} ${size}" shape-rendering="crispEdges" aria-hidden="true"><rect width="${size}" height="${size}" fill="#fff"/><path d="${path}" fill="${ink}"/></svg>`;
}

/** A link a QR code may hold: an http or https address of 500 characters at most (applications.md, rule 80). */
export function isQrLink(link: string | null | undefined): boolean {
  if (!link || link.length > 500) return false;
  try {
    const url = new URL(link);
    return url.protocol === "http:" || url.protocol === "https:";
  } catch {
    return false;
  }
}
