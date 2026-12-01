// The turn of a portrait screen (players.md, rules 15 and 16): the class that turns the stage, applied only while the device sends a landscape picture.

/** « turn-90 » or « turn-270 » for a portrait screen; null for a landscape one, or a state from a server that knows no format. */
export function turnClass(rotation: number | undefined): string | null {
  return rotation === 90 || rotation === 270 ? `turn-${rotation}` : null;
}
