// The turn of a portrait screen (players.md, rules 15 and 16): the class that turns the stage, applied only while the device sends a landscape picture.

/** The classes that flip the stage left to right and top to bottom, in the frame of the picture, before its quarter turn (players.md, rule 16 bis). */
export function mirrorClasses(x: boolean | null | undefined, y: boolean | null | undefined): string[] {
  return [...(x ? ["mirror-x"] : []), ...(y ? ["mirror-y"] : [])];
}

/** « turn-90 » or « turn-270 » for a portrait screen; null for a landscape one, or a state from a server that knows no format. */
export function turnClass(rotation: number | undefined): string | null {
  return rotation === 90 || rotation === 270 ? `turn-${rotation}` : null;
}
