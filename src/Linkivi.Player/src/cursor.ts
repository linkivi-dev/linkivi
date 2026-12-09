// Pointeur de la souris (players.md, règle 11 bis) : caché tant qu'on ne bouge pas la souris, et 3 secondes après le dernier mouvement.
export const idleClass = "cursor-idle";
export const idleDelayMs = 3000;

interface Root {
  classList: { add(name: string): void; remove(name: string): void };
}

/** Hides the pointer from the start; a move shows it again until the pointer has been still for a moment. */
export function hideIdleCursor(
  root: Root,
  onMove: (listener: () => void) => void,
  later: (run: () => void, ms: number) => number,
  cancel: (id: number) => void,
): void {
  root.classList.add(idleClass);
  let timer: number | undefined;
  onMove(() => {
    root.classList.remove(idleClass);
    if (timer !== undefined) cancel(timer);
    timer = later(() => root.classList.add(idleClass), idleDelayMs);
  });
}
