// What Chromium's launcher on a Raspberry Pi does for the page (players.md, rules 44, 45, 47 and 49; ADR 0051 and 0052): `linkiviShell` takes an order as
// JSON, `linkiviShellAnswer` receives the answer. Absent in a browser, in the Android app and on a Pi whose package is older.
declare global {
  interface Window {
    linkiviShell?: (order: string) => void;
    linkiviShellAnswer?: (id: number, image: string | null) => void;
    linkiviShellUpdate?: (state: string) => void;
  }
}

export interface PiShell {
  /** Chromium starts again; true when asked. */
  restart(): boolean;
  /** The screen on or off, through HDMI. */
  screen(on: boolean): void;
  /** The picture of the page, a JPEG in base64. */
  capture(): Promise<string>;
  /** The Pi installs the package that Linkivi serves; `tell` receives where it stands, as `updated` of the Android app gives it. */
  update(tell: (state: string) => void): void;
}

const waiting = new Map<number, { done: (image: string) => void; fail: (error: Error) => void }>();
let last = 0;

export function piShell(): PiShell | null {
  const send = typeof window === "undefined" ? undefined : window.linkiviShell;
  if (!send) return null;
  window.linkiviShellAnswer ??= (id, image) => {
    const asked = waiting.get(id);
    waiting.delete(id);
    if (image) asked?.done(image);
    else asked?.fail(new Error("capture"));
  };
  return {
    restart() {
      send(JSON.stringify({ do: "restart" }));
      return true;
    },
    screen: (on) => send(JSON.stringify({ do: "screen", on })),
    update(tell) {
      window.linkiviShellUpdate = tell;
      send(JSON.stringify({ do: "update" }));
    },
    capture: () =>
      new Promise((done, fail) => {
        const id = ++last;
        waiting.set(id, { done, fail });
        window.setTimeout(() => {
          if (waiting.delete(id)) fail(new Error("capture"));
        }, 10_000);
        send(JSON.stringify({ do: "capture", id }));
      }),
  };
}
