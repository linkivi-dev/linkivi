// A paired device: shows its state, gives signs of life, listens for news (players.md, rules 6, 9, 11; ADR 0010).
import { events, heartbeat, state, Unauthorized } from "./api.ts";
import type { Config } from "./config.ts";
import { Playback } from "./playback.ts";
import { backoffSeconds, readEvents } from "./schedule.ts";
import { Stage } from "./views.ts";

const sleep = (ms: number) => new Promise<void>((resolve) => window.setTimeout(resolve, ms));

export class Session {
  private readonly token: string;
  private readonly config: Config;
  private readonly onLost: () => void;
  private readonly playback: Playback;
  private readonly abort = new AbortController();
  private readonly timers: number[] = [];
  private current: string | null = null;
  private shown: string | null = null;
  private stopped = false;

  constructor(root: HTMLElement, token: string, config: Config, onLost: () => void) {
    this.token = token;
    this.config = config;
    this.onLost = onLost;
    this.playback = new Playback(new Stage(root), token, (revision) => this.confirm(revision), (error) => this.fail(error));
  }

  run(): void {
    void this.load();
    this.timers.push(window.setInterval(() => void this.beat(), this.config.heartbeatMs));
    this.timers.push(window.setInterval(() => void this.load(), this.config.statePollMs));
    void this.listen();
  }

  private async load(): Promise<void> {
    try {
      const next = await state(this.token);
      if (!this.stopped && next.revision !== this.current) {
        this.current = next.revision;
        this.playback.play(next);
      }
    } catch (error) {
      this.fail(error);
    }
  }

  private confirm(revision: string): void {
    this.shown = revision;
    void this.beat();
  }

  private async beat(): Promise<void> {
    try {
      await heartbeat(this.token, { type: this.config.type, version: this.config.version, revision: this.shown });
    } catch (error) {
      this.fail(error);
    }
  }

  /** The event stream, opened again after a growing delay; it ends for good when the token is refused. */
  private async listen(): Promise<void> {
    for (let attempt = 0; !this.stopped; ) {
      let rest = "";
      try {
        await events(this.token, this.abort.signal, (chunk) => {
          const read = readEvents(rest + chunk);
          rest = read.rest;
          attempt = 0;
          if (read.revisions.some((revision) => revision !== this.current)) {
            void this.load();
          }
        });
      } catch (error) {
        this.fail(error);
      }
      if (!this.stopped) {
        await sleep(backoffSeconds(attempt++) * 1000);
      }
    }
  }

  private fail(error: unknown): void {
    if (error instanceof Unauthorized && !this.stopped) {
      this.stopped = true;
      this.abort.abort();
      this.timers.forEach((timer) => window.clearInterval(timer));
      this.playback.stop();
      this.onLost();
    }
  }
}
