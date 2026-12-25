// The bridge of a shell that keeps the files on its own disk (players.md, rule 23; ADR 0023).
// In a browser there is none: the player keeps its files in the browser's cache (rule 10).
import type { VideoBridge } from "./nativeVideo.ts";

export interface NativeBridge extends Partial<VideoBridge> {
  /** What the shell is, as JSON: { "type": "androidtv", "version": "1.0", "system": "Android 14", "update": "auto" }. */
  shell(): string;
  /** Every file of the received version; the shell downloads the missing ones and deletes the others. */
  keep(token: string, urls: string): void;
  /** The local address of a kept file, or "" (the file then goes first in line). */
  file(url: string): string;
  /** The share downloaded, from 0 to 1, or -1 after a failure. */
  share(url: string): number;
  /** What the hidden settings show: name, revision, online, settings code. */
  report(json: string): void;
  /** The screen was deleted or paired again. */
  forget(): void;
  /** The app starts again (rule 44). This and what follows are missing in an older app. */
  restart?(): void;
  /** Every wanted file is downloaded again, each replacing the old one once complete (rule 46). */
  refetch?(): void;
  /** The share of `refetch` done, from 0 to 1. */
  refetched?(): number;
  /** Asks for the image of the window, its longest side at most `side` pixels (rule 47). */
  capture?(side: number): void;
  /** The image asked, a JPEG in base64; "" while it is not ready, "-" after a failure. */
  captured?(): string;
  /** The app updates itself from Linkivi (rule 49). */
  update?(): void;
  /** Where it stands: « downloading:<percent> », « installing », « confirm » or « failed:<reason> ». */
  updated?(): string;
  /** The page of a customer now shown, or "": the app starts the player again when that page freezes it (rule 21). */
  watch?(page: string): void;
  /** The page that froze the player before this start, or ""; told once. */
  frozen?(): string;
}

declare global {
  interface Window {
    LinkiviNative?: NativeBridge;
  }
}

export function nativeBridge(): NativeBridge | null {
  return typeof window === "undefined" ? null : (window.LinkiviNative ?? null);
}

/** The file failed to arrive: it is skipped like an image that does not load (rule 12). */
export class NotKept extends Error {}

/** Waits until the shell keeps the file, telling its share meanwhile; its local address. */
export async function keptByShell(
  bridge: NativeBridge,
  url: string,
  onShare: (share: number) => void,
  wait: (ms: number) => Promise<void>,
  pollMs = 500,
): Promise<string> {
  for (;;) {
    const local = bridge.file(url);
    if (local) {
      return local;
    }
    const share = bridge.share(url);
    if (share < 0) {
      throw new NotKept(url);
    }
    onShare(share);
    await wait(pollMs);
  }
}

/** The files to keep, once each, in the order they are played. */
export function uniqueFiles(urls: readonly string[]): string[] {
  return [...new Set(urls)];
}

export interface ShellReport {
  player: string;
  name: string | null;
  revision: string | null;
  online: boolean;
  settingsCode: string | null;
  /** The last video that could not be played, and why; null when none failed. */
  videoError: string | null;
}
