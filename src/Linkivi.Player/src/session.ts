// A paired device: shows its state, gives signs of life, listens for news (players.md, rules 6, 9, 10, 11; ADR 0010).
import { Unplayable } from "./video.ts";
import { newsOf } from "./feed/news.ts";
import { forecastOf } from "./weather/forecast.ts";
import { activeSlot, isAwake, localTime, sleepsByHand } from "./agenda.ts";
import { events, heartbeat, state, Unauthorized, type PlayerState } from "./api.ts";
import { clockOffset } from "./sync.ts";
import { playerVersion, shellOfBridge, type Config } from "./config.ts";
import { filesOf, isOffline } from "./offline.ts";
import { Playback } from "./playback.ts";
import { backoffSeconds, readEvents, type Command } from "./schedule.ts";
import { nativeBridge, type ShellReport } from "./native.ts";
import { keptImage, purge, savedState, saveState } from "./store.ts";
import { Stage } from "./views.ts";
import { followBuild } from "./update.ts";
import { blockedPages, onBlockedChange } from "./page/blocked.ts";
import { everyImage, showingOf, type Showing } from "./parts.ts";
import { relabel, useLanguage } from "./language.ts";
import { obey, screenOff } from "./remote.ts";

const sleep = (ms: number) => new Promise<void>((resolve) => window.setTimeout(resolve, ms));

export class Session {
  private readonly token: string;
  private readonly config: Config;
  private readonly onLost: () => void;
  private readonly onFirstShown: () => void;
  private readonly stage: Stage;
  private readonly playback: Playback;
  /** The playbacks of the parts of a scene, the first one confirming what is shown (scenes.md, rule 15). */
  private parts: Playback[] = [];
  private readonly abort = new AbortController();
  private readonly timers: number[] = [];
  private current: string | null = null;
  private shown: string | null = null;
  private stopped = false;
  private lastAnswer = Date.now();
  private latest: PlayerState | null = null;
  private slot = -1;
  private asleep = false;
  private lastBeat = 0;
  private settingsCode: string | null = null;
  private wasOffline: boolean | null = null;
  /** The last video that could not be played, for the hidden settings of a shell. */
  private videoError: string | null = null;
  /** The server's clock minus the device's, for a synchronized zone (ADR 0026). */
  private offset = 0;

  constructor(root: HTMLElement, token: string, config: Config, onFirstShown: () => void, onLost: () => void) {
    this.token = token;
    this.config = config;
    this.onFirstShown = onFirstShown;
    this.onLost = onLost;
    this.stage = new Stage(root, config.texts.Offline);
    this.playback = new Playback(
      this.stage,
      token,
      config.texts,
      (revision) => this.confirm(revision),
      (error) => this.fail(error),
      () => Date.now() + this.offset,
    );
  }

  /** Plays the last state kept on the device at once, then asks the server for news. */
  run(): void {
    const kept = savedState();
    if (kept) {
      this.current = kept.revision;
      void this.announceLocalCopy(kept);
      this.show(kept);
    } else {
      this.stage.status(this.config.texts.Loading);
    }
    void this.load();
    this.timers.push(window.setInterval(() => this.watch(), Math.min(1000, this.config.offlineAfterMs)));
    this.timers.push(window.setInterval(() => void this.beat(true), this.config.heartbeatMs));
    this.timers.push(
      window.setInterval(() => {
        if (!this.asleep) void this.load();
      }, this.config.statePollMs),
    );
    this.timers.push(window.setInterval(() => this.followAgenda(), 20_000));
    onBlockedChange(() => void this.beat());
    void this.listen();
  }

  /** « Playing the copy kept on this device » for 4 seconds, when the first file is really kept here. */
  private async announceLocalCopy(kept: PlayerState): Promise<void> {
    const text = this.config.texts.LocalCopy;
    const first = kept.images.length === 0 ? undefined : filesOf(kept.images[0])[0];
    const bridge = nativeBridge();
    if (first === undefined || !(bridge ? bridge.file(first) : await keptImage(first))) {
      return;
    }
    this.stage.status(text, false);
    window.setTimeout(() => {
      if (this.stage.statusText === this.config.texts.LocalCopy) this.stage.status(null);
    }, 4000);
  }

  private async load(): Promise<void> {
    try {
      const sent = Date.now();
      const next = await state(this.token);
      if (next.serverTime) this.offset = clockOffset(next.serverTime, sent, Date.now());
      this.answered();
      this.settingsCode = next.settingsCode ?? null;
      this.followLanguage(next.language);
      this.report(next);
      if (!this.stopped && next.revision !== this.current) {
        this.current = next.revision;
        saveState(next);
        void purge(next);
        if (followBuild(next.build, this.config.build)) return;
        this.show(next);
      } else if (!this.stopped && followBuild(next.build, this.config.build)) {
        return;
      }
    } catch (error) {
      this.fail(error);
    }
  }

  /**
   * Plays the images of the slot that applies now, or the screen's own playlist (ecrans.md, rules 31 and 36);
   * a standby, programmed or asked by hand (rule 53), shows nothing and downloads nothing (rule 44).
   */
  private show(next: PlayerState): void {
    this.latest = next;
    this.slot = this.slotNow(next);
    this.asleep = this.sleepsNow(next);
    screenOff(this.asleep);
    const showing = showingOf(next, this.slot);
    this.stage.lay(showing.widgets, next.timeZone, (url) => newsOf(this.token, url), (url) => forecastOf(this.token, url), this.config.texts.CountdownUnits);
    this.parts.forEach((part) => part.dispose());
    this.parts = [];
    if (this.asleep) {
      this.playback.sleep(next.revision);
      return;
    }
    if (showing.parts) {
      this.playScene(next, showing.parts, showing.rows);
    } else {
      this.stage.parts(null);
      this.playback.play({ ...next, images: [...showing.images] });
    }
    void this.playback.keep(everyImage(next).flatMap(filesOf));
  }

  /**
   * A scene split in parts (scenes.md, rule 15): each part plays its playlist at its own pace on its own stage; the first one says when
   * the screen shows the revision. Only the first part has sound: the server mutes the others.
   */
  private playScene(next: PlayerState, parts: Showing["parts"] & object, rows: boolean): void {
    this.playback.leave();
    this.stage.turn(next.rotation, next.mirrorX, next.mirrorY);
    const roots = this.stage.parts(parts.map((part) => part.weight), rows);
    this.parts = parts.map((part, index) => {
      const playback = new Playback(
        new Stage(roots[index], this.config.texts.Offline),
        this.token,
        this.config.texts,
        index === 0 ? (revision) => this.confirm(revision) : () => undefined,
        (error) => this.fail(error),
        () => Date.now() + this.offset,
      );
      playback.play({ ...next, images: part.images, sync: false, rotation: 0, mirrorX: false, mirrorY: false, widgets: null, parts: null });
      return playback;
    });
  }

  private slotNow(state: PlayerState): number {
    const now = new Date();
    return activeSlot(state.slots, localTime(now, state.timeZone), isAwake(state.awakeUntil, now));
  }

  private sleepsNow(state: PlayerState): boolean {
    const slot = this.slotNow(state);
    return sleepsByHand(state.sleep, new Date()) || (slot >= 0 && (state.slots ?? [])[slot].sleep);
  }

  /** At the minute a slot or a standby starts or ends, without network too, the other playlist takes over. */
  private followAgenda(): void {
    const latest = this.latest;
    if (!this.stopped && latest && (this.slotNow(latest) !== this.slot || this.sleepsNow(latest) !== this.asleep)) {
      this.show(latest);
    }
  }

  /** The organization's language (players.md, rule 13): the badge and the note shown now take its words at once. */
  private followLanguage(language: string | null | undefined): void {
    const before = { ...this.config.texts };
    if (!useLanguage(this.config, language)) return;
    this.stage.offlineText(this.config.texts.Offline);
    const note = relabel(this.stage.statusText, before, this.config.texts);
    if (note !== null) this.stage.retext(note);
  }

  private confirm(revision: string): void {
    this.onFirstShown();
    if (this.stage.statusText === this.config.texts.Loading) this.stage.status(null);
    this.shown = revision;
    void this.beat();
  }

  /** A sign of life; on the timer, a screen in standby gives one only every few minutes (rule 44). */
  private async beat(timer = false): Promise<void> {
    if (timer && this.asleep && Date.now() - this.lastBeat < this.config.sleepHeartbeatMs) {
      return;
    }
    this.lastBeat = Date.now();
    try {
      await heartbeat(this.token, {
        type: this.config.type,
        version: this.config.version,
        revision: this.shown,
        system: this.config.system ?? null,
        // Read again: a permission given on the device changes it.
        update: shellOfBridge()?.update ?? this.config.update ?? null,
        blockedPages: this.latest ? blockedPages(everyImage(this.latest).flatMap(filesOf)) : [],
      });
      this.answered();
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
          this.answered();
          if (read.revisions.some((revision) => revision !== this.current)) {
            void this.load();
          }
          read.commands.forEach((command) => void this.obey(command));
        });
      } catch (error) {
        this.fail(error);
      }
      if (!this.stopped) {
        await sleep(backoffSeconds(attempt++) * 1000);
      }
    }
  }

  /** An action asked from the back-office (rules 43 to 47); one that fails is not tried again: the person sees it and asks again. */
  private async obey(command: Command): Promise<void> {
    try {
      await obey(this.token, command, {
        files: () => (this.latest ? everyImage(this.latest).flatMap(filesOf) : []),
        load: () => this.load(),
        replay: () => {
          if (!this.stopped && this.latest) this.show(this.latest);
        },
      });
    } catch (error) {
      this.fail(error);
    }
  }

  private answered(): void {
    this.lastAnswer = Date.now();
    this.watch();
  }

  /** The « Offline » badge after a while without any answer from the server (rule 10). */
  private watch(): void {
    const offline = isOffline(this.lastAnswer, Date.now(), this.config.offlineAfterMs);
    this.stage.offline(offline);
    if (offline !== this.wasOffline) {
      this.wasOffline = offline;
      this.report(this.latest);
    }
  }

  /** What the hidden settings of a shell show (players.md, rules 25 and 26). */
  private report(shown: PlayerState | null): void {
    const report: ShellReport = {
      player: playerVersion,
      name: shown?.name ?? null,
      revision: shown?.revision ?? null,
      online: this.wasOffline !== true,
      settingsCode: this.settingsCode,
      videoError: this.videoError,
    };
    nativeBridge()?.report(JSON.stringify(report));
  }

  private fail(error: unknown): void {
    if (error instanceof Unplayable) {
      this.videoError = error.message;
      this.report(this.latest);
      return;
    }
    if (error instanceof Unauthorized && !this.stopped) {
      this.stopped = true;
      this.abort.abort();
      this.timers.forEach((timer) => window.clearInterval(timer));
      this.playback.stop();
      this.parts.forEach((part) => part.dispose());
      screenOff(false);
      this.onLost();
    }
  }
}
