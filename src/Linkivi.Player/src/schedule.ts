// Pure logic of the player, tested with node --test.

/** « 482913 » is shown « 482 913 » (decision 6 of ecrans.md). */
export function formatCode(code: string): string {
  return code.length === 6 ? `${code.slice(0, 3)} ${code.slice(3)}` : code;
}

/** Delay before the n-th reconnection (0 first): 1, 2, 4… seconds, at most 60. */
export function backoffSeconds(attempt: number): number {
  return Math.min(60, Math.pow(2, Math.max(0, attempt)));
}

/**
 * The image after `current` in the loop, skipping those that failed to load (players.md, rule 12);
 * null when every image failed.
 */
export function nextIndex(current: number, count: number, failed: ReadonlySet<number>): number | null {
  for (let step = 1; step <= count; step++) {
    const candidate = (current + step) % count;
    if (!failed.has(candidate)) {
      return candidate;
    }
  }
  return null;
}

/** An action asked from the back-office (players.md, rule 43). */
export interface Command {
  id: string;
  action: string;
}

/** The revisions and the orders announced by a chunk of the event stream, with the unfinished rest to keep. */
export function readEvents(buffer: string): { revisions: string[]; commands: Command[]; rest: string } {
  const normalized = buffer.replace(/\r\n/g, "\n");
  const blocks = normalized.split("\n\n");
  const rest = blocks.pop() ?? "";
  const revisions: string[] = [];
  const commands: Command[] = [];
  for (const block of blocks) {
    let event = "message";
    let data = "";
    for (const line of block.split("\n")) {
      if (line.startsWith("event:")) {
        event = line.slice(6).trim();
      } else if (line.startsWith("data:")) {
        data += line.slice(5).trim();
      }
    }
    if (event === "revision" && data.length > 0) {
      revisions.push(data);
    } else if (event === "command") {
      const command = commandOf(data);
      if (command) commands.push(command);
    }
  }
  return { revisions, commands, rest };
}

function commandOf(data: string): Command | null {
  try {
    const { id, action } = JSON.parse(data) as Partial<Command>;
    return typeof id === "string" && typeof action === "string" ? { id, action } : null;
  } catch {
    return null;
  }
}
