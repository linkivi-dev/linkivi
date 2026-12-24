// Where a video of the device's own player goes on the screen (players.md, rule 23 bis; ADR 0049): pure logic, tested with node --test.

export interface Box {
  left: number;
  top: number;
  width: number;
  height: number;
}

/** The picture inside its layer, as « object-fit » and « object-position » would place it. */
export function pictureIn(layer: { width: number; height: number }, picture: { width: number; height: number }, fit: string, position: string): Box {
  if (picture.width <= 0 || picture.height <= 0) return { left: 0, top: 0, width: layer.width, height: layer.height };
  const scales = [layer.width / picture.width, layer.height / picture.height];
  const scale = fit === "cover" ? Math.max(...scales) : Math.min(...scales);
  const width = picture.width * scale;
  const height = picture.height * scale;
  const [x = 50, y = 50] = position.split(" ").map((part) => (part.endsWith("%") ? parseFloat(part) : 50));
  return { left: ((layer.width - width) * x) / 100 + 0, top: ((layer.height - height) * y) / 100 + 0, width, height };
}

/** A clip path that leaves the picture's place open in the backdrop; `scale` is how much the backdrop is enlarged around its middle. */
export function holeIn(layer: { width: number; height: number }, picture: Box, scale: number): string {
  const inside = (value: number, size: number) => size / 2 + (Math.min(size, Math.max(0, value)) - size / 2) / scale;
  const left = inside(picture.left, layer.width).toFixed(1);
  const right = inside(picture.left + picture.width, layer.width).toFixed(1);
  const top = inside(picture.top, layer.height).toFixed(1);
  const bottom = inside(picture.top + picture.height, layer.height).toFixed(1);
  return `path(evenodd, "M0 0H${layer.width}V${layer.height}H0Z M${left} ${top}H${right}V${bottom}H${left}Z")`;
}

/** The linear part of a CSS matrix, its columns (a, b) and (c, d). */
export interface Turn {
  a: number;
  b: number;
  c: number;
  d: number;
}

/** `outer` applied after `inner`. */
export function combine(outer: Turn, inner: Turn): Turn {
  return {
    a: outer.a * inner.a + outer.c * inner.b,
    b: outer.b * inner.a + outer.d * inner.b,
    c: outer.a * inner.c + outer.c * inner.d,
    d: outer.b * inner.c + outer.d * inner.d,
  };
}

/** The turn that undoes a quarter turn and flips. */
export function undo(turn: Turn): Turn {
  const whole = (value: number) => Math.round(value) + 0;
  return { a: whole(turn.a), b: whole(turn.c), c: whole(turn.b), d: whole(turn.d) };
}

/** The same turn as a scale followed by a rotation, in degrees: what an Android view takes. */
export function asView(turn: Turn): { angle: number; scaleX: number; scaleY: number } {
  const scaleX = Math.hypot(turn.a, turn.b) || 1;
  return {
    angle: Math.round((Math.atan2(turn.b, turn.a) * 180 * 100) / Math.PI) / 100,
    scaleX,
    scaleY: (turn.a * turn.d - turn.b * turn.c) / scaleX,
  };
}
